using System.Collections;
using System.Data;
using System.Data.Common;

#pragma warning disable CS8764, CS8765

namespace MockUp.Tests.Support;

internal sealed class FakeDbConnection : DbConnection
{
    private ConnectionState _state = ConnectionState.Closed;

    public Queue<int> NonQueryResults { get; } = new();
    public Queue<object?> ScalarResults { get; } = new();
    public Queue<IReadOnlyList<IDictionary<string, object?>>> ReaderResults { get; } = new();
    public Queue<Exception> NonQueryExceptions { get; } = new();
    public List<RecordedCommand> Commands { get; } = new();
    public FakeDbTransaction? Transaction { get; private set; }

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
        Transaction = new FakeDbTransaction(this, isolationLevel);
        return Transaction;
    }

    protected override DbCommand CreateDbCommand() => new FakeDbCommand(this);

    internal int ExecuteNonQuery(FakeDbCommand command)
    {
        Record(command);
        if (NonQueryExceptions.Count > 0)
        {
            throw NonQueryExceptions.Dequeue();
        }

        return NonQueryResults.Count > 0 ? NonQueryResults.Dequeue() : 0;
    }

    internal object? ExecuteScalar(FakeDbCommand command)
    {
        Record(command);
        return ScalarResults.Count > 0 ? ScalarResults.Dequeue() : null;
    }

    internal DbDataReader ExecuteReader(FakeDbCommand command)
    {
        Record(command);
        var rows = ReaderResults.Count > 0
            ? ReaderResults.Dequeue()
            : Array.Empty<IDictionary<string, object?>>();
        return new FakeDbDataReader(rows);
    }

    private void Record(FakeDbCommand command)
    {
        Commands.Add(new RecordedCommand(command.CommandText ?? string.Empty, command.GetParameters()));
    }
}

internal sealed class FakeDbCommand : DbCommand
{
    private readonly FakeDbConnection _connection;
    private readonly FakeDbParameterCollection _parameters = new();

    public FakeDbCommand(FakeDbConnection connection)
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

    public override int ExecuteNonQuery() => _connection.ExecuteNonQuery(this);

    public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
        => Task.FromResult(ExecuteNonQuery());

    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        => _connection.ExecuteReader(this);

    protected override Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken)
        => Task.FromResult(ExecuteDbDataReader(behavior));

    public override object? ExecuteScalar() => _connection.ExecuteScalar(this);

    public override Task<object?> ExecuteScalarAsync(CancellationToken cancellationToken)
        => Task.FromResult(ExecuteScalar());

    public override void Prepare()
    {
    }

    protected override DbParameter CreateDbParameter() => new FakeDbParameter();

    internal IDictionary<string, object?> GetParameters()
    {
        var values = new Dictionary<string, object?>();
        foreach (DbParameter parameter in _parameters)
        {
            values[parameter.ParameterName ?? string.Empty] = parameter.Value;
        }

        return values;
    }
}

internal sealed class FakeDbDataReader : DbDataReader
{
    private readonly IReadOnlyList<IDictionary<string, object?>> _rows;
    private readonly List<string> _columns;
    private int _index = -1;

    public FakeDbDataReader(IReadOnlyList<IDictionary<string, object?>> rows)
    {
        _rows = rows;
        _columns = rows
            .SelectMany(row => row.Keys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (_columns.Count == 0)
        {
            _columns.AddRange([
                "customer_id",
                "username",
                "password_hash",
                "email",
                "first_name",
                "last_name",
                "tier_id",
                "tier_name",
                "description",
                "monthly_price",
                "is_popular",
                "is_preselected",
                "feedback_level",
                "tier_rank",
                "service_id",
                "name",
                "category",
                "value",
                "is_premium_only",
                "is_available",
                "monthly_limit",
                "transaction_id",
                "interview_request_id",
                "transaction_date",
                "quantity_used",
                "value_at_time",
                "tier_at_time",
                "usage_count",
                "created_at",
                "updated_at"
            ]);
        }
    }

    public override object this[int ordinal] => GetValue(ordinal);
    public override object this[string name] => GetValue(GetOrdinal(name));
    public override int Depth => 0;
    public override int FieldCount => _columns.Count;
    public override bool HasRows => _rows.Count > 0;
    public override bool IsClosed => false;
    public override int RecordsAffected => 0;

    public override bool GetBoolean(int ordinal) => Convert.ToBoolean(GetValue(ordinal));
    public override byte GetByte(int ordinal) => Convert.ToByte(GetValue(ordinal));
    public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) => 0;
    public override char GetChar(int ordinal) => Convert.ToChar(GetValue(ordinal));
    public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) => 0;
    public override string GetDataTypeName(int ordinal) => GetFieldType(ordinal).Name;
    public override DateTime GetDateTime(int ordinal) => (DateTime)GetValue(ordinal);
    public override decimal GetDecimal(int ordinal) => Convert.ToDecimal(GetValue(ordinal));
    public override double GetDouble(int ordinal) => Convert.ToDouble(GetValue(ordinal));
    public override Type GetFieldType(int ordinal) => GetValue(ordinal).GetType();
    public override float GetFloat(int ordinal) => Convert.ToSingle(GetValue(ordinal));
    public override Guid GetGuid(int ordinal) => (Guid)GetValue(ordinal);
    public override short GetInt16(int ordinal) => Convert.ToInt16(GetValue(ordinal));
    public override int GetInt32(int ordinal) => Convert.ToInt32(GetValue(ordinal));
    public override long GetInt64(int ordinal) => Convert.ToInt64(GetValue(ordinal));
    public override string GetName(int ordinal) => _columns[ordinal];

    public override int GetOrdinal(string name)
    {
        var ordinal = _columns.FindIndex(column => string.Equals(column, name, StringComparison.OrdinalIgnoreCase));
        if (ordinal < 0)
        {
            throw new IndexOutOfRangeException(name);
        }

        return ordinal;
    }

    public override string GetString(int ordinal) => Convert.ToString(GetValue(ordinal)) ?? string.Empty;

    public override object GetValue(int ordinal)
    {
        var value = _rows[_index][_columns[ordinal]];
        return value ?? DBNull.Value;
    }

    public override int GetValues(object[] values)
    {
        var count = Math.Min(values.Length, FieldCount);
        for (var i = 0; i < count; i++)
        {
            values[i] = GetValue(i);
        }

        return count;
    }

    public override bool IsDBNull(int ordinal) => GetValue(ordinal) is DBNull;
    public override bool NextResult() => false;

    public override bool Read()
    {
        if (_index + 1 >= _rows.Count)
        {
            return false;
        }

        _index++;
        return true;
    }

    public override Task<bool> ReadAsync(CancellationToken cancellationToken)
        => Task.FromResult(Read());

    public override IEnumerator GetEnumerator() => _rows.GetEnumerator();
}

internal sealed class FakeDbParameterCollection : DbParameterCollection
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

    public override void Clear() => _items.Clear();
    public override bool Contains(object value) => _items.Contains((DbParameter)value);
    public override bool Contains(string value) => _items.Any(parameter => parameter.ParameterName == value);
    public override void CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);
    public override IEnumerator GetEnumerator() => _items.GetEnumerator();
    public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);
    public override int IndexOf(string parameterName) => _items.FindIndex(parameter => parameter.ParameterName == parameterName);
    public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);
    public override void Remove(object value) => _items.Remove((DbParameter)value);
    public override void RemoveAt(int index) => _items.RemoveAt(index);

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

    protected override void SetParameter(int index, DbParameter value) => _items[index] = value;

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

internal sealed class FakeDbTransaction : DbTransaction
{
    private readonly FakeDbConnection _connection;

    public FakeDbTransaction(FakeDbConnection connection, IsolationLevel isolationLevel)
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
    }
}

internal sealed class FakeDbParameter : DbParameter
{
    public override DbType DbType { get; set; }
    public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
    public override bool IsNullable { get; set; }
    public override string? ParameterName { get; set; } = string.Empty;
    public override string? SourceColumn { get; set; } = string.Empty;
    public override object? Value { get; set; }
    public override bool SourceColumnNullMapping { get; set; }
    public override int Size { get; set; }
    public override byte Precision { get; set; }
    public override byte Scale { get; set; }
    public override DataRowVersion SourceVersion { get; set; } = DataRowVersion.Current;

    public override void ResetDbType()
    {
    }
}

internal sealed record RecordedCommand(string CommandText, IDictionary<string, object?> Parameters);
