using System.Data.Common;
using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;
using MockUp.Tests.Support;
using MySqlConnector;

namespace MockUp.Tests;

[TestFixture]
public class CustomerSignupServiceTests
{
    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    [Test]
    public void Constructor_WithValidConfiguration_DoesNotThrow()
    {
        Assert.DoesNotThrow(() => new CustomerSignupService(StubConfig()));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => new CustomerSignupService(config));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var service = new ExposedCustomerSignupService(StubConfig());

        using var connection = service.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public void GetLastInsertedId_WithMySqlCommand_ReturnsCommandValue()
    {
        var service = new ExposedCustomerSignupService(StubConfig());

        var id = service.GetLastInsertedIdForTest(new MySqlCommand());

        Assert.That(id, Is.EqualTo(0));
    }

    [Test]
    public void IsDuplicateUsernameException_WithGeneralException_ReturnsFalse()
    {
        var service = new ExposedCustomerSignupService(StubConfig());

        var isDuplicate = service.IsDuplicateUsernameExceptionForTest(new InvalidOperationException());

        Assert.That(isDuplicate, Is.False);
    }

    [Test]
    public void IsDuplicateUsernameException_WithUsernameMySqlDuplicate_ReturnsTrue()
    {
        var service = new ExposedCustomerSignupService(StubConfig());
        var exception = MySqlExceptionFactory.DuplicateKey("uq_customers_username");

        var isDuplicate = service.IsDuplicateUsernameExceptionForTest(exception);

        Assert.That(isDuplicate, Is.True);
    }

    [Test]
    public void IsDuplicateUsernameException_WithDifferentMySqlDuplicate_ReturnsFalse()
    {
        var service = new ExposedCustomerSignupService(StubConfig());
        var exception = MySqlExceptionFactory.DuplicateKey("uq_customers_email");

        var isDuplicate = service.IsDuplicateUsernameExceptionForTest(exception);

        Assert.That(isDuplicate, Is.False);
    }

    [Test]
    public void IsDuplicateCustomerEmailException_WithEmailMySqlDuplicate_ReturnsTrue()
    {
        var service = new ExposedCustomerSignupService(StubConfig());
        var exception = MySqlExceptionFactory.DuplicateKey("uq_customers_email");

        var isDuplicate = service.IsDuplicateCustomerEmailExceptionForTest(exception);

        Assert.That(isDuplicate, Is.True);
    }

    [Test]
    public void IsDuplicateCustomerEmailException_WithDifferentMySqlDuplicate_ReturnsFalse()
    {
        var service = new ExposedCustomerSignupService(StubConfig());
        var exception = MySqlExceptionFactory.DuplicateKey("uq_customers_username");

        var isDuplicate = service.IsDuplicateCustomerEmailExceptionForTest(exception);

        Assert.That(isDuplicate, Is.False);
    }

    [Test]
    public void CreateAsync_WithNullCustomer_ThrowsArgumentNullException()
    {
        var service = new CustomerSignupService(StubConfig());

        Assert.ThrowsAsync<ArgumentNullException>(async () => await service.CreateAsync(null!));
    }

    [Test]
    public async Task CreateAsync_TrimsInputsAndReturnsInsertedId()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(1);
        var service = new TestCustomerSignupService(StubConfig(), connection, insertedId: 123);
        var customer = new Customer
        {
            Username = " alice ",
            PasswordHash = "hash",
            Email = " Alice@Example.COM ",
            FirstName = " Alice ",
            LastName = " Anders ",
            TierId = 2,
            CreatedAt = new DateTime(2026, 1, 1),
            UpdatedAt = new DateTime(2026, 1, 2)
        };

        var id = await service.CreateAsync(customer);

        Assert.That(id, Is.EqualTo(123));
        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands[0].CommandText, Does.Contain("INSERT INTO customers"));
            Assert.That(connection.Commands[0].Parameters["@username"], Is.EqualTo("alice"));
            Assert.That(connection.Commands[0].Parameters["@password_hash"], Is.EqualTo("hash"));
            Assert.That(connection.Commands[0].Parameters["@email"], Is.EqualTo("alice@example.com"));
            Assert.That(connection.Commands[0].Parameters["@first_name"], Is.EqualTo("Alice"));
            Assert.That(connection.Commands[0].Parameters["@last_name"], Is.EqualTo("Anders"));
            Assert.That(connection.Commands[0].Parameters["@tier_id"], Is.EqualTo(2));
            Assert.That(connection.Commands[0].Parameters["@created_at"], Is.EqualTo(new DateTime(2026, 1, 1)));
            Assert.That(connection.Commands[0].Parameters["@updated_at"], Is.EqualTo(new DateTime(2026, 1, 2)));
        });
    }

    [Test]
    public void CreateAsync_WithDuplicateUsername_ThrowsDuplicateUsernameException()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryExceptions.Enqueue(new InvalidOperationException("duplicate"));
        var service = new DuplicateAwareSignupService(StubConfig(), connection);
        var customer = new Customer { Username = " alice " };

        var ex = Assert.ThrowsAsync<DuplicateUsernameException>(async () => await service.CreateAsync(customer));

        Assert.That(ex!.Message, Does.Contain("alice"));
    }

    [Test]
    public void CreateAsync_WithDuplicateEmail_ThrowsDuplicateCustomerEmailException()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryExceptions.Enqueue(new InvalidOperationException("duplicate email"));
        var service = new DuplicateEmailAwareSignupService(StubConfig(), connection);
        var customer = new Customer { Username = "alice", Email = " Alice@Example.COM " };

        var ex = Assert.ThrowsAsync<DuplicateCustomerEmailException>(async () => await service.CreateAsync(customer));

        Assert.That(ex!.Email, Is.EqualTo("alice@example.com"));
    }

    private class TestCustomerSignupService : CustomerSignupService
    {
        private readonly DbConnection _connection;
        private readonly long _insertedId;

        public TestCustomerSignupService(IConfiguration configuration, DbConnection connection, long insertedId)
            : base(configuration)
        {
            _connection = connection;
            _insertedId = insertedId;
        }

        protected override DbConnection CreateConnection() => _connection;
        protected override long GetLastInsertedId(DbCommand command) => _insertedId;
    }

    private sealed class DuplicateAwareSignupService : TestCustomerSignupService
    {
        public DuplicateAwareSignupService(IConfiguration configuration, DbConnection connection)
            : base(configuration, connection, insertedId: 0)
        {
        }

        protected override bool IsDuplicateUsernameException(Exception ex) => ex is InvalidOperationException;
    }

    private sealed class DuplicateEmailAwareSignupService : TestCustomerSignupService
    {
        public DuplicateEmailAwareSignupService(IConfiguration configuration, DbConnection connection)
            : base(configuration, connection, insertedId: 0)
        {
        }

        protected override bool IsDuplicateCustomerEmailException(Exception ex) => ex is InvalidOperationException;
    }

    private sealed class ExposedCustomerSignupService : CustomerSignupService
    {
        public ExposedCustomerSignupService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
        public long GetLastInsertedIdForTest(DbCommand command) => base.GetLastInsertedId(command);
        public bool IsDuplicateUsernameExceptionForTest(Exception ex) => base.IsDuplicateUsernameException(ex);
        public bool IsDuplicateCustomerEmailExceptionForTest(Exception ex) => base.IsDuplicateCustomerEmailException(ex);
    }
}
