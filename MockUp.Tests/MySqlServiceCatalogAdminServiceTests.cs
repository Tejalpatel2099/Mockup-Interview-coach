using System.Collections;
using System.Data;
using System.Data.Common;
using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;
using MySqlConnector;

#pragma warning disable CS8764, CS8765

namespace MockUp.Tests;

[TestFixture]
public class MySqlServiceCatalogAdminServiceTests
{
    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static AdminServiceUpdateRequest CreateRequest() => new()
    {
        ServiceId = 1,
        Name = "Updated Service",
        Description = "Updated description",
        Category = "Practice",
        Value = 11.50m,
        FreeLimit = 0,
        LimitedLimit = 4,
        PremiumLimit = -1
    };

    private sealed class TestService : MySqlServiceCatalogAdminService
    {
        private readonly DbConnection _connection;

        public TestService(IConfiguration configuration, DbConnection connection)
            : base(configuration)
        {
            _connection = connection;
        }

        protected override DbConnection CreateConnection() => _connection;
    }

    private sealed class ExposedService : MySqlServiceCatalogAdminService
    {
        public ExposedService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
    }

    [Test]
    public void Constructor_WithValidConfiguration_DoesNotThrow()
    {
        Assert.DoesNotThrow(() => new MySqlServiceCatalogAdminService(StubConfig()));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => new MySqlServiceCatalogAdminService(config));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var service = new ExposedService(StubConfig());

        using var connection = service.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public void UpdateAsync_WithNullRequest_ThrowsArgumentNullException()
    {
        var service = new MySqlServiceCatalogAdminService(StubConfig());

        Assert.ThrowsAsync<ArgumentNullException>(async () => await service.UpdateAsync(null!));
    }

    [TestCase("", "Updated description", "Practice")]
    [TestCase("Updated Service", "", "Practice")]
    [TestCase("Updated Service", "Updated description", "")]
    public void UpdateAsync_WithBlankTextFields_ThrowsArgumentException(
        string name,
        string description,
        string category)
    {
        var request = CreateRequest();
        request.Name = name;
        request.Description = description;
        request.Category = category;
        var service = new MySqlServiceCatalogAdminService(StubConfig());

        Assert.ThrowsAsync<ArgumentException>(async () => await service.UpdateAsync(request));
    }

    [Test]
    public void UpdateAsync_WithNegativeValue_ThrowsArgumentOutOfRangeException()
    {
        var request = CreateRequest();
        request.Value = -0.01m;
        var service = new MySqlServiceCatalogAdminService(StubConfig());

        Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await service.UpdateAsync(request));
    }

    [TestCase(-2, 4, -1)]
    [TestCase(0, -2, -1)]
    [TestCase(0, 4, -2)]
    public void UpdateAsync_WithTierLimitBelowMinusOne_ThrowsArgumentOutOfRangeException(
        int freeLimit,
        int limitedLimit,
        int premiumLimit)
    {
        var request = CreateRequest();
        request.FreeLimit = freeLimit;
        request.LimitedLimit = limitedLimit;
        request.PremiumLimit = premiumLimit;
        var service = new MySqlServiceCatalogAdminService(StubConfig());

        Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await service.UpdateAsync(request));
    }

    [Test]
    public void UpdateAsync_WithNoRequiredTier_ThrowsArgumentException()
    {
        var request = CreateRequest();
        request.FreeLimit = 0;
        request.LimitedLimit = 0;
        request.PremiumLimit = 0;
        var service = new MySqlServiceCatalogAdminService(StubConfig());

        Assert.ThrowsAsync<ArgumentException>(async () => await service.UpdateAsync(request));
    }

    [Test]
    public async Task UpdateAsync_UpdatesServiceAndTierLimits_ThenCommits()
    {
        var connection = new RecordingDbConnection();
        connection.Behaviors.Enqueue(_ => 1);
        connection.Behaviors.Enqueue(_ => 1);
        connection.Behaviors.Enqueue(_ => 1);
        connection.Behaviors.Enqueue(_ => 1);

        var service = new TestService(StubConfig(), connection);

        var updated = await service.UpdateAsync(CreateRequest());

        Assert.That(updated, Is.True);
        Assert.That(connection.Transaction, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(connection.Transaction!.Committed, Is.True);
            Assert.That(connection.Transaction.RolledBack, Is.False);
            Assert.That(connection.Commands, Has.Count.EqualTo(4));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("UPDATE services"));
            Assert.That(connection.Commands[1].CommandText, Does.Contain("tier_service_limits"));
            Assert.That(connection.Commands[2].CommandText, Does.Contain("tier_service_limits"));
            Assert.That(connection.Commands[3].CommandText, Does.Contain("tier_service_limits"));
            Assert.That(connection.Commands[0].Parameters["@name"], Is.EqualTo("Updated Service"));
            Assert.That(connection.Commands[0].CommandText, Does.Not.Contain("is_available"));
            Assert.That(connection.Commands[0].Parameters.ContainsKey("@is_available"), Is.False);
            Assert.That(connection.Commands[0].Parameters["@is_premium_only"], Is.EqualTo(true));
            Assert.That(connection.Commands[1].Parameters["@tier_id"], Is.EqualTo(1));
            Assert.That(connection.Commands[1].Parameters["@monthly_limit"], Is.EqualTo(0));
            Assert.That(connection.Commands[2].Parameters["@tier_id"], Is.EqualTo(2));
            Assert.That(connection.Commands[2].Parameters["@monthly_limit"], Is.EqualTo(4));
            Assert.That(connection.Commands[3].Parameters["@tier_id"], Is.EqualTo(3));
            Assert.That(connection.Commands[3].Parameters["@monthly_limit"], Is.EqualTo(-1));
        });
    }

    [Test]
    public async Task UpdateAsync_ReturnsFalseAndRollsBack_WhenServiceRowIsMissing()
    {
        var connection = new RecordingDbConnection();
        connection.Behaviors.Enqueue(_ => 0);

        var service = new TestService(StubConfig(), connection);

        var updated = await service.UpdateAsync(CreateRequest());

        Assert.That(updated, Is.False);
        Assert.Multiple(() =>
        {
            Assert.That(connection.Transaction, Is.Not.Null);
            Assert.That(connection.Transaction!.Committed, Is.False);
            Assert.That(connection.Transaction.RolledBack, Is.True);
            Assert.That(connection.Commands, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void UpdateAsync_RollsBackAndRethrows_WhenTierUpdateFails()
    {
        var connection = new RecordingDbConnection();
        connection.Behaviors.Enqueue(_ => 1);
        connection.Behaviors.Enqueue(_ => throw new InvalidOperationException("boom"));

        var service = new TestService(StubConfig(), connection);

        Assert.ThrowsAsync<InvalidOperationException>(async () => await service.UpdateAsync(CreateRequest()));
        Assert.Multiple(() =>
        {
            Assert.That(connection.Transaction, Is.Not.Null);
            Assert.That(connection.Transaction!.Committed, Is.False);
            Assert.That(connection.Transaction.RolledBack, Is.True);
            Assert.That(connection.Commands, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public void UpdateAsync_PreservesOriginalException_WhenRollbackFails()
    {
        var connection = new RecordingDbConnection { ThrowOnRollback = true };
        connection.Behaviors.Enqueue(_ => 1);
        connection.Behaviors.Enqueue(_ => throw new InvalidOperationException("boom"));

        var service = new TestService(StubConfig(), connection);

        var exception = Assert.ThrowsAsync<InvalidOperationException>(async () => await service.UpdateAsync(CreateRequest()));
        Assert.Multiple(() =>
        {
            Assert.That(exception!.Message, Is.EqualTo("boom"));
            Assert.That(connection.Transaction, Is.Not.Null);
            Assert.That(connection.Transaction!.Committed, Is.False);
            Assert.That(connection.Transaction.RolledBack, Is.True);
        });
    }

    private sealed class RecordingDbConnection : DbConnection
    {
        private ConnectionState _state = ConnectionState.Closed;

        public Queue<Func<RecordingDbCommand, int>> Behaviors { get; } = new();
        public List<RecordedCommand> Commands { get; } = new();
        public RecordingDbTransaction? Transaction { get; private set; }
        public bool ThrowOnRollback { get; set; }

        public override string? ConnectionString { get; set; } = string.Empty;
        public override string Database => "test";
        public override string DataSource => "test";
        public override string ServerVersion => "1.0";
        public override ConnectionState State => _state;

        public override void ChangeDatabase(string databaseName)
        {
        }

        public override void Close()
        {
            _state = ConnectionState.Closed;
        }

        public override void Open()
        {
            _state = ConnectionState.Open;
        }

        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
        {
            Transaction = new RecordingDbTransaction(this, isolationLevel);
            return Transaction;
        }

        protected override DbCommand CreateDbCommand()
        {
            return new RecordingDbCommand(this);
        }

        internal void Record(RecordingDbCommand command)
        {
            Commands.Add(new RecordedCommand(command.CommandText ?? string.Empty, command.GetParameters()));
        }

        internal bool TryDequeueBehavior(out Func<RecordingDbCommand, int> behavior)
        {
            if (Behaviors.Count == 0)
            {
                behavior = _ => throw new InvalidOperationException("No behavior was configured for the fake connection.");
                return false;
            }

            behavior = Behaviors.Dequeue();
            return true;
        }
    }

    private sealed class RecordingDbTransaction : DbTransaction
    {
        private readonly RecordingDbConnection _connection;

        public RecordingDbTransaction(RecordingDbConnection connection, IsolationLevel isolationLevel)
        {
            _connection = connection;
            IsolationLevel = isolationLevel;
        }

        public bool Committed { get; private set; }
        public bool RolledBack { get; private set; }
        public override IsolationLevel IsolationLevel { get; }

        protected override DbConnection DbConnection => _connection;

        public override void Commit()
        {
            Committed = true;
        }

        public override void Rollback()
        {
            RolledBack = true;
            if (_connection.ThrowOnRollback)
            {
                throw new InvalidOperationException("rollback failed");
            }
        }
    }

    private sealed class RecordingDbCommand : DbCommand
    {
        private readonly RecordingDbConnection _connection;
        private readonly RecordingParameterCollection _parameters = new();

        public RecordingDbCommand(RecordingDbConnection connection)
        {
            _connection = connection;
            DbConnection = connection;
        }

        public override string? CommandText { get; set; } = string.Empty;
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; } = CommandType.Text;
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }

        protected override DbConnection? DbConnection { get; set; }
        protected override DbParameterCollection DbParameterCollection => _parameters;
        protected override DbTransaction? DbTransaction { get; set; }

        public override void Cancel()
        {
        }

        public override int ExecuteNonQuery()
        {
            _connection.Record(this);
            if (!_connection.TryDequeueBehavior(out var behavior))
            {
                throw new InvalidOperationException("No behavior configured.");
            }

            return behavior(this);
        }

        public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(ExecuteNonQuery());
        }

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            throw new NotSupportedException();
        }

        public override object ExecuteScalar()
        {
            throw new NotSupportedException();
        }

        public override void Prepare()
        {
        }

        protected override DbParameter CreateDbParameter()
        {
            return new RecordingDbParameter();
        }

        public IDictionary<string, object?> GetParameters()
        {
            var values = new Dictionary<string, object?>();

            foreach (DbParameter parameter in _parameters)
            {
                values[parameter.ParameterName ?? string.Empty] = parameter.Value;
            }

            return values;
        }
    }

    private sealed class RecordingParameterCollection : DbParameterCollection
    {
        private readonly List<DbParameter> _items = new();

        public override int Count => _items.Count;
        public override object SyncRoot => this;

        public override int Add(object value)
        {
            _items.Add((DbParameter)value);
            return _items.Count - 1;
        }

        public override void AddRange(Array values)
        {
            foreach (var value in values)
            {
                Add(value!);
            }
        }

        public override void Clear()
        {
            _items.Clear();
        }

        public override bool Contains(object value) => _items.Contains((DbParameter)value);
        public override bool Contains(string value) => _items.Any(parameter => parameter.ParameterName == value);

        public override void CopyTo(Array array, int index)
        {
            ((ICollection)_items).CopyTo(array, index);
        }

        public override IEnumerator GetEnumerator() => _items.GetEnumerator();
        public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);
        public override int IndexOf(string parameterName) => _items.FindIndex(parameter => parameter.ParameterName == parameterName);

        public override void Insert(int index, object value)
        {
            _items.Insert(index, (DbParameter)value);
        }

        public override void Remove(object value)
        {
            _items.Remove((DbParameter)value);
        }

        public override void RemoveAt(int index)
        {
            _items.RemoveAt(index);
        }

        public override void RemoveAt(string parameterName)
        {
            var index = IndexOf(parameterName);
            if (index >= 0)
            {
                _items.RemoveAt(index);
            }
        }

        protected override DbParameter GetParameter(int index) => _items[index];

        protected override DbParameter GetParameter(string parameterName)
            => _items.First(parameter => parameter.ParameterName == parameterName);

        protected override void SetParameter(int index, DbParameter value)
        {
            _items[index] = value;
        }

        protected override void SetParameter(string parameterName, DbParameter value)
        {
            var index = IndexOf(parameterName);
            if (index >= 0)
            {
                _items[index] = value;
            }
            else
            {
                _items.Add(value);
            }
        }
    }

    private sealed class RecordingDbParameter : DbParameter
    {
        public override DbType DbType { get; set; }
        public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
        public override bool IsNullable { get; set; }
        public override string? ParameterName { get; set; } = string.Empty;
        public override string? SourceColumn { get; set; } = string.Empty;
        public override bool SourceColumnNullMapping { get; set; }
        public override int Size { get; set; }
        public override byte Precision { get; set; }
        public override byte Scale { get; set; }
        public override DataRowVersion SourceVersion { get; set; } = DataRowVersion.Current;
        public override object? Value { get; set; }

        public override void ResetDbType()
        {
        }
    }

    private sealed record RecordedCommand(string CommandText, IDictionary<string, object?> Parameters);
}
