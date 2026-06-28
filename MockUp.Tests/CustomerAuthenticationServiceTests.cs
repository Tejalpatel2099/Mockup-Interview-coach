using System.Data.Common;
using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;
using MockUp.Tests.Support;
using MySqlConnector;

namespace MockUp.Tests;

[TestFixture]
public class CustomerAuthenticationServiceTests
{
    private CustomerAuthenticationService _service = null!;

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    [SetUp]
    public void SetUp()
    {
        _service = new CustomerAuthenticationService(StubConfig());
    }

    [Test]
    public void Constructor_WithValidConfiguration_DoesNotThrow()
    {
        Assert.DoesNotThrow(() => new CustomerAuthenticationService(StubConfig()));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => new CustomerAuthenticationService(config));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var service = new ExposedCustomerAuthenticationService(StubConfig());

        using var connection = service.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public void HashPassword_WithValidInputs_ReturnsNonEmptyHash()
    {
        var customer = new Customer { Username = "testuser" };

        var hash = _service.HashPassword(customer, "SecurePass123");

        Assert.That(hash, Is.Not.Null.And.Not.Empty);
    }

    [Test]
    public void HashPassword_WithNullCustomer_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _service.HashPassword(null!, "password"));
    }

    [Test]
    public void HashPassword_WithWhitespacePassword_ThrowsArgumentException()
    {
        var customer = new Customer { Username = "testuser" };

        Assert.Throws<ArgumentException>(() => _service.HashPassword(customer, "   "));
    }

    [Test]
    public async Task AuthenticateAsync_WithValidPassword_ReturnsCustomer()
    {
        var connection = new FakeDbConnection();
        var service = new TestCustomerAuthenticationService(StubConfig(), connection);
        var seededCustomer = new Customer { Id = 42, Username = "alice", Email = "alice@example.com" };
        var hash = service.HashPassword(seededCustomer, "correct-password");
        connection.ReaderResults.Enqueue([CustomerRow(passwordHash: hash)]);

        var customer = await service.AuthenticateAsync(" alice ", "correct-password");

        Assert.That(customer, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(customer!.Username, Is.EqualTo("alice"));
            Assert.That(connection.Commands, Has.Count.EqualTo(1));
            Assert.That(connection.Commands[0].Parameters["@username"], Is.EqualTo("alice"));
        });
    }

    [Test]
    public async Task AuthenticateAsync_WithInvalidPassword_ReturnsNull()
    {
        var connection = new FakeDbConnection();
        var service = new TestCustomerAuthenticationService(StubConfig(), connection);
        var seededCustomer = new Customer { Id = 42, Username = "alice", Email = "alice@example.com" };
        var hash = service.HashPassword(seededCustomer, "correct-password");
        connection.ReaderResults.Enqueue([CustomerRow(passwordHash: hash)]);

        var customer = await service.AuthenticateAsync("alice", "wrong-password");

        Assert.That(customer, Is.Null);
    }

    [Test]
    public async Task AuthenticateAsync_WithMissingUser_ReturnsNull()
    {
        var connection = new FakeDbConnection();
        var service = new TestCustomerAuthenticationService(StubConfig(), connection);
        connection.ReaderResults.Enqueue([]);

        var customer = await service.AuthenticateAsync("nobody", "password");

        Assert.That(customer, Is.Null);
    }

    [Test]
    public void AuthenticateAsync_WithBlankUsername_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(async () => await _service.AuthenticateAsync(" ", "password"));
    }

    [Test]
    public void AuthenticateAsync_WithBlankPassword_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(async () => await _service.AuthenticateAsync("alice", " "));
    }

    [Test]
    public async Task FindByUsernameAsync_MapsCustomerRow()
    {
        var connection = new FakeDbConnection();
        var service = new TestCustomerAuthenticationService(StubConfig(), connection);
        connection.ReaderResults.Enqueue([CustomerRow()]);

        var customer = await service.FindByUsernameAsync(" alice ");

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
            Assert.That(connection.Commands[0].CommandText, Does.Contain("is_deleted = 0"));
        });
    }

    [Test]
    public void FindByUsernameAsync_WithBlankUsername_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(async () => await _service.FindByUsernameAsync(" "));
    }

    [Test]
    public async Task FindByEmailAsync_MapsCustomerRowAndNormalizesEmail()
    {
        var connection = new FakeDbConnection();
        var service = new TestCustomerAuthenticationService(StubConfig(), connection);
        connection.ReaderResults.Enqueue([CustomerRow()]);

        var customer = await service.FindByEmailAsync(" Alice@Example.COM ");

        Assert.That(customer, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(customer!.Username, Is.EqualTo("alice"));
            Assert.That(connection.Commands[0].Parameters["@email"], Is.EqualTo("alice@example.com"));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("is_deleted = 0"));
        });
    }

    [Test]
    public async Task FindByEmailAsync_WithMissingEmail_ReturnsNull()
    {
        var connection = new FakeDbConnection();
        var service = new TestCustomerAuthenticationService(StubConfig(), connection);
        connection.ReaderResults.Enqueue([]);

        var customer = await service.FindByEmailAsync("missing@example.com");

        Assert.That(customer, Is.Null);
    }

    [Test]
    public void FindByEmailAsync_WithBlankEmail_ThrowsArgumentException()
    {
        Assert.ThrowsAsync<ArgumentException>(async () => await _service.FindByEmailAsync(" "));
    }

    [Test]
    public void CreatePrincipal_WithValidCustomer_ContainsExpectedClaims()
    {
        var customer = new Customer
        {
            Id = 42,
            Username = "jdoe",
            Email = "jdoe@example.com"
        };

        var principal = _service.CreatePrincipal(customer);

        Assert.Multiple(() =>
        {
            Assert.That(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, Is.EqualTo("42"));
            Assert.That(principal.FindFirst(ClaimTypes.Name)?.Value, Is.EqualTo("jdoe"));
            Assert.That(principal.FindFirst(ClaimTypes.Email)?.Value, Is.EqualTo("jdoe@example.com"));
            Assert.That(principal.FindFirst(ClaimTypes.Role)?.Value, Is.EqualTo(CustomerAuthenticationService.CustomerRole));
            Assert.That(principal.Identity?.AuthenticationType, Is.EqualTo("Cookies"));
        });
    }

    [Test]
    public void CreatePrincipal_WithNullCustomer_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _service.CreatePrincipal(null!));
    }

    private static Dictionary<string, object?> CustomerRow(string passwordHash = "hash") => new()
    {
        ["customer_id"] = 42,
        ["username"] = "alice",
        ["password_hash"] = passwordHash,
        ["email"] = "alice@example.com",
        ["first_name"] = "Alice",
        ["last_name"] = "Anders",
        ["tier_id"] = 2,
        ["created_at"] = new DateTime(2026, 1, 1),
        ["updated_at"] = new DateTime(2026, 1, 2)
    };

    private sealed class TestCustomerAuthenticationService : CustomerAuthenticationService
    {
        private readonly DbConnection _connection;

        public TestCustomerAuthenticationService(IConfiguration configuration, DbConnection connection)
            : base(configuration)
        {
            _connection = connection;
        }

        protected override DbConnection CreateConnection() => _connection;
    }

    private sealed class ExposedCustomerAuthenticationService : CustomerAuthenticationService
    {
        public ExposedCustomerAuthenticationService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
    }
}
