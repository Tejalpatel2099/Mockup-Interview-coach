using System.Data.Common;
using Microsoft.Extensions.Configuration;
using MockUp.Services;
using MockUp.Tests.Support;
using MySqlConnector;

namespace MockUp.Tests;

[TestFixture]
public class CustomerProfileServiceTests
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
        Assert.DoesNotThrow(() => new CustomerProfileService(StubConfig()));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => new CustomerProfileService(config));
    }

    [Test]
    public void Constructor_WithEmptyConnectionString_DoesNotThrow()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = ""
            })
            .Build();

        Assert.DoesNotThrow(() => new CustomerProfileService(config));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var service = new ExposedCustomerProfileService(StubConfig());

        using var connection = service.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public async Task UpdateProfileAsync_TrimsInputsAndReturnsTrue_WhenRowUpdated()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(1);
        var service = new TestCustomerProfileService(StubConfig(), connection);

        var updated = await service.UpdateProfileAsync(42, " Alice ", " Anders ", " alice@example.com ");

        Assert.That(updated, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands[0].CommandText, Does.Contain("UPDATE customers"));
            Assert.That(connection.Commands[0].Parameters["@first_name"], Is.EqualTo("Alice"));
            Assert.That(connection.Commands[0].Parameters["@last_name"], Is.EqualTo("Anders"));
            Assert.That(connection.Commands[0].Parameters["@email"], Is.EqualTo("alice@example.com"));
            Assert.That(connection.Commands[0].Parameters["@customer_id"], Is.EqualTo(42));
            Assert.That(connection.Commands[0].Parameters["@updated_at"], Is.TypeOf<DateTime>());
        });
    }

    [Test]
    public async Task UpdateProfileAsync_ReturnsFalse_WhenNoRowUpdated()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(0);
        var service = new TestCustomerProfileService(StubConfig(), connection);

        var updated = await service.UpdateProfileAsync(42, "Alice", "Anders", "alice@example.com");

        Assert.That(updated, Is.False);
    }

    [Test]
    public async Task GetByIdAsync_MapsCustomerRow()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([CustomerRow()]);
        var service = new TestCustomerProfileService(StubConfig(), connection);

        var customer = await service.GetByIdAsync(42);

        Assert.That(customer, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(customer!.Id, Is.EqualTo(42));
            Assert.That(customer.Username, Is.EqualTo("alice"));
            Assert.That(customer.PasswordHash, Is.EqualTo("hash"));
            Assert.That(customer.Email, Is.EqualTo("alice@example.com"));
            Assert.That(customer.FirstName, Is.EqualTo("Alice"));
            Assert.That(customer.LastName, Is.EqualTo("Anders"));
            Assert.That(customer.TierId, Is.EqualTo(2));
            Assert.That(customer.CreatedAt, Is.EqualTo(new DateTime(2026, 1, 1)));
            Assert.That(customer.UpdatedAt, Is.EqualTo(new DateTime(2026, 1, 2)));
            Assert.That(connection.Commands[0].Parameters["@customer_id"], Is.EqualTo(42));
        });
    }

    [Test]
    public async Task GetByIdAsync_ReturnsNull_WhenCustomerMissing()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([]);
        var service = new TestCustomerProfileService(StubConfig(), connection);

        var customer = await service.GetByIdAsync(404);

        Assert.That(customer, Is.Null);
    }

    [Test]
    public async Task DeleteAsync_AnonymizesCustomerAndDeletesPrivateChildren_AndReturnsTrue()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(1);
        connection.NonQueryResults.Enqueue(1);
        connection.NonQueryResults.Enqueue(3);
        var service = new TestCustomerProfileService(StubConfig(), connection);

        var deleted = await service.DeleteAsync(42);

        Assert.That(deleted, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands, Has.Count.EqualTo(3));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("UPDATE customers"));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("is_deleted = 1"));
            Assert.That(connection.Commands[0].CommandText, Does.Not.Contain("DELETE FROM customers"));
            Assert.That(connection.Commands[1].CommandText, Does.Contain("DELETE FROM customer_external_logins"));
            Assert.That(connection.Commands[2].CommandText, Does.Contain("DELETE FROM interview_requests"));
            Assert.That(connection.Commands.Any(c => c.CommandText.Contains("DELETE FROM transactions")), Is.False);
            Assert.That(connection.Commands[0].Parameters["@username"], Is.EqualTo("deleted_user_42"));
            Assert.That(connection.Commands[0].Parameters["@email"], Is.EqualTo("deleted+42@deleted.mockup.local"));
            Assert.That(connection.Commands[0].Parameters["@first_name"], Is.EqualTo("Deleted"));
            Assert.That(connection.Commands[0].Parameters["@last_name"], Is.EqualTo("User"));
            Assert.That(connection.Commands[0].Parameters["@password_hash"], Is.EqualTo("deleted-account"));
            Assert.That(connection.Commands[0].Parameters["@customer_id"], Is.EqualTo(42));
            Assert.That(connection.Commands[1].Parameters["@customer_id"], Is.EqualTo(42));
            Assert.That(connection.Commands[2].Parameters["@customer_id"], Is.EqualTo(42));
            Assert.That(connection.Transaction?.Committed, Is.True);
        });
    }

    [Test]
    public async Task DeleteAsync_ReturnsFalse_WhenCustomerRowMissing()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(0);
        var service = new TestCustomerProfileService(StubConfig(), connection);

        var deleted = await service.DeleteAsync(42);

        Assert.That(deleted, Is.False);
        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands, Has.Count.EqualTo(1));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("UPDATE customers"));
            Assert.That(connection.Transaction?.RolledBack, Is.True);
        });
    }

    [Test]
    public void DeleteAsync_RollsBackAndRethrows_WhenCommandFails()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryExceptions.Enqueue(new InvalidOperationException("boom"));
        var service = new TestCustomerProfileService(StubConfig(), connection);

        Assert.ThrowsAsync<InvalidOperationException>(async () => await service.DeleteAsync(42));
        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands, Has.Count.EqualTo(1));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("UPDATE customers"));
            Assert.That(connection.Transaction?.RolledBack, Is.True);
            Assert.That(connection.Transaction?.Committed, Is.False);
        });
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

    private sealed class TestCustomerProfileService : CustomerProfileService
    {
        private readonly DbConnection _connection;

        public TestCustomerProfileService(IConfiguration configuration, DbConnection connection)
            : base(configuration)
        {
            _connection = connection;
        }

        protected override DbConnection CreateConnection() => _connection;
    }

    private sealed class ExposedCustomerProfileService : CustomerProfileService
    {
        public ExposedCustomerProfileService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
    }
}
