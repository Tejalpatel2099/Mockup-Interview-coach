using System.Data.Common;
using Microsoft.Extensions.Configuration;
using MockUp.Services;
using MockUp.Tests.Support;
using MySqlConnector;

namespace MockUp.Tests;

[TestFixture]
public class CustomerDirectoryServiceTests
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
        Assert.DoesNotThrow(() => new CustomerDirectoryService(StubConfig()));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => new CustomerDirectoryService(config));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var service = new ExposedCustomerDirectoryService(StubConfig());

        using var connection = service.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public async Task GetAllAsync_MapsCustomerRows()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([
            new Dictionary<string, object?>
            {
                ["customer_id"] = 1,
                ["username"] = "alice",
                ["email"] = "alice@example.com",
                ["tier_id"] = 2,
                ["created_at"] = new DateTime(2026, 1, 1)
            },
            new Dictionary<string, object?>
            {
                ["customer_id"] = 2,
                ["username"] = "bob",
                ["email"] = "bob@example.com",
                ["tier_id"] = 3,
                ["created_at"] = new DateTime(2026, 1, 2)
            }
        ]);
        var service = new TestCustomerDirectoryService(StubConfig(), connection);

        var customers = await service.GetAllAsync();

        Assert.That(customers, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(customers[0].Username, Is.EqualTo("alice"));
            Assert.That(customers[0].Email, Is.EqualTo("alice@example.com"));
            Assert.That(customers[0].TierId, Is.EqualTo(2));
            Assert.That(customers[0].CreatedAt, Is.EqualTo(new DateTime(2026, 1, 1)));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("is_deleted = 0"));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("ORDER BY created_at DESC"));
        });
    }

    [Test]
    public async Task GetAllAsync_WithNoRows_ReturnsEmptyList()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([]);
        var service = new TestCustomerDirectoryService(StubConfig(), connection);

        var customers = await service.GetAllAsync();

        Assert.That(customers, Is.Empty);
    }

    [Test]
    public async Task GetCountAsync_ReturnsScalarCount()
    {
        var connection = new FakeDbConnection();
        connection.ScalarResults.Enqueue(7L);
        var service = new TestCustomerDirectoryService(StubConfig(), connection);

        var count = await service.GetCountAsync();

        Assert.That(count, Is.EqualTo(7));
        Assert.That(connection.Commands[0].CommandText, Does.Contain("COUNT"));
        Assert.That(connection.Commands[0].CommandText, Does.Contain("is_deleted = 0"));
    }

    private sealed class TestCustomerDirectoryService : CustomerDirectoryService
    {
        private readonly DbConnection _connection;

        public TestCustomerDirectoryService(IConfiguration configuration, DbConnection connection)
            : base(configuration)
        {
            _connection = connection;
        }

        protected override DbConnection CreateConnection() => _connection;
    }

    private sealed class ExposedCustomerDirectoryService : CustomerDirectoryService
    {
        public ExposedCustomerDirectoryService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
    }
}
