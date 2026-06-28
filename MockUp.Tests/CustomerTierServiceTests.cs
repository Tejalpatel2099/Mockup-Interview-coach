using System.Data.Common;
using Microsoft.Extensions.Configuration;
using MockUp.Services;
using MockUp.Tests.Support;
using MySqlConnector;

namespace MockUp.Tests;

[TestFixture]
public class CustomerTierServiceTests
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
        Assert.DoesNotThrow(() => new CustomerTierService(StubConfig()));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => new CustomerTierService(config));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var service = new ExposedCustomerTierService(StubConfig());

        using var connection = service.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public async Task UpdateTierAsync_WritesExpectedParametersAndReturnsTrue()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(1);
        var service = new TestCustomerTierService(StubConfig(), connection);

        var updated = await service.UpdateTierAsync(42, 3);

        Assert.That(updated, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands[0].CommandText, Does.Contain("UPDATE customers"));
            Assert.That(connection.Commands[0].Parameters["@tier_id"], Is.EqualTo(3));
            Assert.That(connection.Commands[0].Parameters["@customer_id"], Is.EqualTo(42));
            Assert.That(connection.Commands[0].Parameters["@updated_at"], Is.TypeOf<DateTime>());
        });
    }

    [Test]
    public async Task UpdateTierAsync_ReturnsFalse_WhenCustomerMissing()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(0);
        var service = new TestCustomerTierService(StubConfig(), connection);

        var updated = await service.UpdateTierAsync(42, 3);

        Assert.That(updated, Is.False);
    }

    private sealed class TestCustomerTierService : CustomerTierService
    {
        private readonly DbConnection _connection;

        public TestCustomerTierService(IConfiguration configuration, DbConnection connection)
            : base(configuration)
        {
            _connection = connection;
        }

        protected override DbConnection CreateConnection() => _connection;
    }

    private sealed class ExposedCustomerTierService : CustomerTierService
    {
        public ExposedCustomerTierService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
    }
}
