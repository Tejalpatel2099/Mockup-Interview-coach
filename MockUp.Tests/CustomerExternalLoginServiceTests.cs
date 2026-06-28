using System.Data.Common;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;
using MockUp.Tests.Support;
using MySqlConnector;

namespace MockUp.Tests;

[TestFixture]
public class CustomerExternalLoginServiceTests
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
        Assert.DoesNotThrow(() => new CustomerExternalLoginService(StubConfig()));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => new CustomerExternalLoginService(config));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var service = new ExposedCustomerExternalLoginService(StubConfig());

        using var connection = service.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public void GetLastInsertedId_WithMySqlCommand_ReturnsCommandValue()
    {
        var service = new ExposedCustomerExternalLoginService(StubConfig());

        var id = service.GetLastInsertedIdForTest(new MySqlCommand());

        Assert.That(id, Is.EqualTo(0));
    }

    [Test]
    public void IsDuplicateUsernameException_WithUsernameMySqlDuplicate_ReturnsTrue()
    {
        var service = new ExposedCustomerExternalLoginService(StubConfig());
        var exception = MySqlExceptionFactory.DuplicateKey("uq_customers_username");

        var isDuplicate = service.IsDuplicateUsernameExceptionForTest(exception);

        Assert.That(isDuplicate, Is.True);
    }

    [Test]
    public void IsDuplicateUsernameException_WithDifferentMySqlDuplicate_ReturnsFalse()
    {
        var service = new ExposedCustomerExternalLoginService(StubConfig());
        var exception = MySqlExceptionFactory.DuplicateKey("uq_customers_email");

        var isDuplicate = service.IsDuplicateUsernameExceptionForTest(exception);

        Assert.That(isDuplicate, Is.False);
    }

    [Test]
    public void IsDuplicateCustomerEmailException_WithEmailMySqlDuplicate_ReturnsTrue()
    {
        var service = new ExposedCustomerExternalLoginService(StubConfig());
        var exception = MySqlExceptionFactory.DuplicateKey("uq_customers_email");

        var isDuplicate = service.IsDuplicateCustomerEmailExceptionForTest(exception);

        Assert.That(isDuplicate, Is.True);
    }

    [Test]
    public void IsDuplicateCustomerEmailException_WithDifferentMySqlDuplicate_ReturnsFalse()
    {
        var service = new ExposedCustomerExternalLoginService(StubConfig());
        var exception = MySqlExceptionFactory.DuplicateKey("uq_customers_username");

        var isDuplicate = service.IsDuplicateCustomerEmailExceptionForTest(exception);

        Assert.That(isDuplicate, Is.False);
    }

    [Test]
    public async Task FindByLoginAsync_WithExistingLogin_ReturnsCustomer()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([CustomerRow()]);
        var service = new TestCustomerExternalLoginService(StubConfig(), connection, insertedId: 0);

        var customer = await service.FindByLoginAsync("Google", "google-subject");

        Assert.That(customer, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(customer!.Id, Is.EqualTo(42));
            Assert.That(customer.Username, Is.EqualTo("alice"));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("c.is_deleted = 0"));
            Assert.That(connection.Commands[0].Parameters["@provider"], Is.EqualTo("Google"));
            Assert.That(connection.Commands[0].Parameters["@provider_key"], Is.EqualTo("google-subject"));
        });
    }

    [Test]
    public async Task FindByLoginAsync_WithMissingLogin_ReturnsNull()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([]);
        var service = new TestCustomerExternalLoginService(StubConfig(), connection, insertedId: 0);

        var customer = await service.FindByLoginAsync("Google", "missing");

        Assert.That(customer, Is.Null);
    }

    [Test]
    public void FindByLoginAsync_WithBlankProvider_ThrowsArgumentException()
    {
        var service = new CustomerExternalLoginService(StubConfig());

        Assert.ThrowsAsync<ArgumentException>(async () => await service.FindByLoginAsync(" ", "key"));
    }

    [Test]
    public async Task CreateLoginAsync_WithValidValues_InsertsExternalLogin()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(1);
        var service = new TestCustomerExternalLoginService(StubConfig(), connection, insertedId: 0);

        await service.CreateLoginAsync(42, " LinkedIn ", " linkedin-subject ");

        var command = connection.Commands.Single();
        Assert.Multiple(() =>
        {
            Assert.That(command.CommandText, Does.Contain("INSERT INTO customer_external_logins"));
            Assert.That(command.Parameters["@customer_id"], Is.EqualTo(42));
            Assert.That(command.Parameters["@provider"], Is.EqualTo("LinkedIn"));
            Assert.That(command.Parameters["@provider_key"], Is.EqualTo("linkedin-subject"));
            Assert.That(command.Parameters["@created_at"], Is.TypeOf<DateTime>());
            Assert.That(command.Parameters["@updated_at"], Is.TypeOf<DateTime>());
        });
    }

    [Test]
    public void CreateLoginAsync_WithInvalidCustomerId_ThrowsArgumentOutOfRangeException()
    {
        var service = new CustomerExternalLoginService(StubConfig());

        Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await service.CreateLoginAsync(0, "LinkedIn", "provider-key"));
    }

    [Test]
    public void CreateLoginAsync_WithBlankProvider_ThrowsArgumentException()
    {
        var service = new CustomerExternalLoginService(StubConfig());

        Assert.ThrowsAsync<ArgumentException>(async () => await service.CreateLoginAsync(1, " ", "provider-key"));
    }

    [Test]
    public void CreateLoginAsync_WithBlankProviderKey_ThrowsArgumentException()
    {
        var service = new CustomerExternalLoginService(StubConfig());

        Assert.ThrowsAsync<ArgumentException>(async () => await service.CreateLoginAsync(1, "LinkedIn", " "));
    }

    [Test]
    public void CreateGoogleCustomerAsync_WithExistingEmail_ThrowsDuplicateCustomerEmailException()
    {
        var connection = new FakeDbConnection();
        connection.ScalarResults.Enqueue(1);
        var service = new TestCustomerExternalLoginService(StubConfig(), connection, insertedId: 0);

        var ex = Assert.ThrowsAsync<DuplicateCustomerEmailException>(async () => await service.CreateGoogleCustomerAsync(
            new GoogleSignInProfile("google-subject", " Alice@Example.COM ", "Alice", "Anders")));

        Assert.That(ex!.Email, Is.EqualTo("alice@example.com"));
        Assert.That(connection.Transaction?.RolledBack, Is.True);
    }

    [Test]
    public async Task CreateGoogleCustomerAsync_WithUnusedEmail_CreatesCustomerAndExternalLogin()
    {
        var connection = new FakeDbConnection();
        connection.ScalarResults.Enqueue(0);
        connection.ScalarResults.Enqueue(1);
        connection.ScalarResults.Enqueue(0);
        connection.NonQueryResults.Enqueue(1);
        connection.NonQueryResults.Enqueue(1);
        var service = new TestCustomerExternalLoginService(StubConfig(), connection, insertedId: 88);

        var customer = await service.CreateGoogleCustomerAsync(
            new GoogleSignInProfile("google-subject", " Alice.Smith@Example.COM ", " Alice ", " Smith "));

        Assert.Multiple(() =>
        {
            Assert.That(customer.Id, Is.EqualTo(88));
            Assert.That(customer.Username, Is.EqualTo("alice_smith2"));
            Assert.That(customer.Email, Is.EqualTo("alice.smith@example.com"));
            Assert.That(customer.FirstName, Is.EqualTo("Alice"));
            Assert.That(customer.LastName, Is.EqualTo("Smith"));
            Assert.That(connection.Transaction?.Committed, Is.True);
            Assert.That(connection.Commands[0].CommandText, Does.Contain("is_deleted = 0"));
            Assert.That(connection.Commands[1].CommandText, Does.Contain("is_deleted = 0"));
        });

        var customerInsert = connection.Commands[^2];
        var loginInsert = connection.Commands[^1];
        Assert.Multiple(() =>
        {
            Assert.That(customerInsert.CommandText, Does.Contain("INSERT INTO customers"));
            Assert.That(customerInsert.Parameters["@username"], Is.EqualTo("alice_smith2"));
            Assert.That(customerInsert.Parameters["@email"], Is.EqualTo("alice.smith@example.com"));
            Assert.That(customerInsert.Parameters["@password_hash"], Is.TypeOf<string>().And.Not.Empty);
            Assert.That(loginInsert.CommandText, Does.Contain("INSERT INTO customer_external_logins"));
            Assert.That(loginInsert.Parameters["@customer_id"], Is.EqualTo(88));
            Assert.That(loginInsert.Parameters["@provider"], Is.EqualTo("Google"));
            Assert.That(loginInsert.Parameters["@provider_key"], Is.EqualTo("google-subject"));
        });
    }

    [Test]
    public async Task CreateGoogleCustomerAsync_WithShortEmailLocalPart_UsesFallbackUsername()
    {
        var connection = new FakeDbConnection();
        connection.ScalarResults.Enqueue(0);
        connection.ScalarResults.Enqueue(0);
        connection.NonQueryResults.Enqueue(1);
        connection.NonQueryResults.Enqueue(1);
        var service = new TestCustomerExternalLoginService(StubConfig(), connection, insertedId: 12);

        var customer = await service.CreateGoogleCustomerAsync(
            new GoogleSignInProfile("google-subject", "a@googlemail.com", null, null));

        Assert.That(customer.Username, Is.EqualTo("google_user"));
    }

    [Test]
    public void CreateGoogleCustomerAsync_WhenCustomerInsertHitsDuplicateEmail_RollsBackAndThrowsDuplicateCustomerEmailException()
    {
        var connection = new FakeDbConnection();
        connection.ScalarResults.Enqueue(0);
        connection.ScalarResults.Enqueue(0);
        connection.NonQueryExceptions.Enqueue(MySqlExceptionFactory.DuplicateKey("uq_customers_email"));
        var service = new TestCustomerExternalLoginService(StubConfig(), connection, insertedId: 0);

        var ex = Assert.ThrowsAsync<DuplicateCustomerEmailException>(async () => await service.CreateGoogleCustomerAsync(
            new GoogleSignInProfile("google-subject", "alice@example.com", "Alice", "Anders")));

        Assert.Multiple(() =>
        {
            Assert.That(ex!.Email, Is.EqualTo("alice@example.com"));
            Assert.That(connection.Transaction?.RolledBack, Is.True);
        });
    }

    [Test]
    public void CreateGoogleCustomerAsync_WhenCustomerInsertHitsDuplicateUsername_RollsBackAndThrowsDuplicateUsernameException()
    {
        var connection = new FakeDbConnection();
        connection.ScalarResults.Enqueue(0);
        connection.ScalarResults.Enqueue(0);
        connection.NonQueryExceptions.Enqueue(MySqlExceptionFactory.DuplicateKey("uq_customers_username"));
        var service = new TestCustomerExternalLoginService(StubConfig(), connection, insertedId: 0);

        var ex = Assert.ThrowsAsync<DuplicateUsernameException>(async () => await service.CreateGoogleCustomerAsync(
            new GoogleSignInProfile("google-subject", "alice@example.com", "Alice", "Anders")));

        Assert.Multiple(() =>
        {
            Assert.That(ex!.Username, Is.EqualTo("alice"));
            Assert.That(connection.Transaction?.RolledBack, Is.True);
        });
    }

    [Test]
    public void CreateGoogleCustomerAsync_WhenUsernameCandidatesAreExhausted_ThrowsInvalidOperationException()
    {
        var connection = new FakeDbConnection();
        connection.ScalarResults.Enqueue(0);
        for (var i = 0; i < 10000; i++)
        {
            connection.ScalarResults.Enqueue(1);
        }

        var service = new TestCustomerExternalLoginService(StubConfig(), connection, insertedId: 0);

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await service.CreateGoogleCustomerAsync(
            new GoogleSignInProfile("google-subject", "alice@example.com", "Alice", "Anders")));

        Assert.That(ex!.Message, Does.Contain("Unable to generate a unique username"));
    }

    private static Dictionary<string, object?> CustomerRow() => new()
    {
        ["customer_id"] = 42,
        ["username"] = "alice",
        ["password_hash"] = "hash",
        ["email"] = "alice@example.com",
        ["first_name"] = "Alice",
        ["last_name"] = "Anders",
        ["tier_id"] = 2,
        ["created_at"] = new DateTime(2026, 1, 1),
        ["updated_at"] = new DateTime(2026, 1, 2)
    };

    private class TestCustomerExternalLoginService : CustomerExternalLoginService
    {
        private readonly DbConnection _connection;
        private readonly long _insertedId;

        public TestCustomerExternalLoginService(IConfiguration configuration, DbConnection connection, long insertedId)
            : base(configuration)
        {
            _connection = connection;
            _insertedId = insertedId;
        }

        protected override DbConnection CreateConnection() => _connection;
        protected override long GetLastInsertedId(DbCommand command) => _insertedId;
    }

    private sealed class ExposedCustomerExternalLoginService : CustomerExternalLoginService
    {
        public ExposedCustomerExternalLoginService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
        public long GetLastInsertedIdForTest(DbCommand command) => base.GetLastInsertedId(command);
        public bool IsDuplicateUsernameExceptionForTest(Exception ex) => base.IsDuplicateUsernameException(ex);
        public bool IsDuplicateCustomerEmailExceptionForTest(Exception ex) => base.IsDuplicateCustomerEmailException(ex);
    }

    // --- BuildUsernameBase edge cases ---

    [TestCase("alice.smith@example.com", "alice_smith")]
    [TestCase(".alice@example.com",      "alice")]
    [TestCase("alice.@example.com",      "alice")]
    [TestCase("alice..smith@example.com","alice_smith")]
    [TestCase("!!!@example.com",         "google_user")]
    [TestCase("ab@example.com",          "google_user")]
    [TestCase("abc@example.com",         "abc")]
    [TestCase("Alice.Smith@example.com", "alice_smith")]
    public void BuildUsernameBase_VariousInputs_ReturnsExpected(string email, string expected)
    {
        var result = InvokeStaticPrivate<string>(typeof(CustomerExternalLoginService), "BuildUsernameBase", email);

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void BuildUsernameBase_LongLocalPart_TruncatesToMaxLength()
    {
        var longEmail = new string('a', 60) + "@example.com";

        var result = InvokeStaticPrivate<string>(typeof(CustomerExternalLoginService), "BuildUsernameBase", longEmail);

        Assert.That(result, Has.Length.EqualTo(50));
        Assert.That(result, Is.EqualTo(new string('a', 50)));
    }

    // --- AppendSuffix ---

    [Test]
    public void AppendSuffix_ShortBase_AppendsSuffixDirectly()
    {
        var result = InvokeStaticPrivate<string>(typeof(CustomerExternalLoginService), "AppendSuffix", "alice", 1);

        Assert.That(result, Is.EqualTo("alice1"));
    }

    [Test]
    public void AppendSuffix_MultiDigitSuffix_AppendedCorrectly()
    {
        var result = InvokeStaticPrivate<string>(typeof(CustomerExternalLoginService), "AppendSuffix", "alice", 42);

        Assert.That(result, Is.EqualTo("alice42"));
    }

    [Test]
    public void AppendSuffix_BaseExactlyAtLimit_NotTrimmed()
    {
        var base49 = new string('a', 49);

        var result = InvokeStaticPrivate<string>(typeof(CustomerExternalLoginService), "AppendSuffix", base49, 1);

        Assert.That(result, Has.Length.EqualTo(50));
        Assert.That(result, Is.EqualTo(base49 + "1"));
    }

    [Test]
    public void AppendSuffix_BaseTooLongForSuffix_BaseIsTrimmed()
    {
        var base50 = new string('a', 50);

        var result = InvokeStaticPrivate<string>(typeof(CustomerExternalLoginService), "AppendSuffix", base50, 1);

        Assert.That(result, Has.Length.EqualTo(50));
        Assert.That(result, Is.EqualTo(new string('a', 49) + "1"));
    }

    [Test]
    public void AppendSuffix_LargeSuffix_BaseTrimsToAccommodate()
    {
        var base50 = new string('a', 50);

        var result = InvokeStaticPrivate<string>(typeof(CustomerExternalLoginService), "AppendSuffix", base50, 100);

        Assert.That(result, Has.Length.EqualTo(50));
        Assert.That(result, Is.EqualTo(new string('a', 47) + "100"));
    }

    private static T InvokeStaticPrivate<T>(Type type, string methodName, params object[] args)
    {
        var method = type.GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.That(method, Is.Not.Null, $"Expected private static method '{methodName}' on {type.Name}.");
        return (T)method!.Invoke(null, args)!;
    }
}
