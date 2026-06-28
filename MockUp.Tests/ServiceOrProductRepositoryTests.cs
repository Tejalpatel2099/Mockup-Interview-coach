using System.Data.Common;
using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;
using MockUp.Tests.Support;
using MySqlConnector;

namespace MockUp.Tests;

[TestFixture]
public class ServiceOrProductRepositoryTests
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
        Assert.DoesNotThrow(() => new ServiceOrProductRepository(StubConfig()));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => new ServiceOrProductRepository(config));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var repository = new ExposedServiceOrProductRepository(StubConfig());

        using var connection = repository.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public async Task GetAllAsync_MapsAllServices()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([
            ServiceRow(1, "Job Listing Analysis", isPremiumOnly: false, isAvailable: true),
            ServiceRow(4, "Voice Mock Interview", isPremiumOnly: true, isAvailable: false)
        ]);
        var repository = new TestServiceOrProductRepository(StubConfig(), connection);

        var services = await repository.GetAllAsync();

        Assert.That(services, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(services[0].Id, Is.EqualTo(1));
            Assert.That(services[0].Name, Is.EqualTo("Job Listing Analysis"));
            Assert.That(services[0].Description, Is.EqualTo("Job Listing Analysis description"));
            Assert.That(services[0].Category, Is.EqualTo("Practice"));
            Assert.That(services[0].Value, Is.EqualTo(9.99m));
            Assert.That(services[0].IsPremiumOnly, Is.False);
            Assert.That(services[0].IsAvailable, Is.True);
            Assert.That(services[1].IsPremiumOnly, Is.True);
            Assert.That(services[1].IsAvailable, Is.False);
            Assert.That(connection.Commands[0].CommandText, Does.Contain("ORDER BY service_id"));
        });
    }

    [Test]
    public async Task GetByIdAsync_MapsSingleServiceAndParameter()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([ServiceRow(5, "Feedback Report", isPremiumOnly: false, isAvailable: true)]);
        var repository = new TestServiceOrProductRepository(StubConfig(), connection);

        var service = await repository.GetByIdAsync(5);

        Assert.That(service, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(service!.Id, Is.EqualTo(5));
            Assert.That(service.Name, Is.EqualTo("Feedback Report"));
            Assert.That(connection.Commands[0].Parameters["@service_id"], Is.EqualTo(5));
        });
    }

    [Test]
    public async Task GetByIdAsync_ReturnsNull_WhenMissing()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([]);
        var repository = new TestServiceOrProductRepository(StubConfig(), connection);

        var service = await repository.GetByIdAsync(999);

        Assert.That(service, Is.Null);
    }

    [TestCase(true, 1, true)]
    [TestCase(false, 0, false)]
    public async Task SetAvailableAsync_WritesExpectedParametersAndReturnsRowStatus(
        bool isAvailable,
        int rowsAffected,
        bool expected)
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(rowsAffected);
        var repository = new TestServiceOrProductRepository(StubConfig(), connection);

        var updated = await repository.SetAvailableAsync(7, isAvailable);

        Assert.That(updated, Is.EqualTo(expected));
        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands[0].CommandText, Does.Contain("UPDATE services"));
            Assert.That(connection.Commands[0].Parameters["@is_available"], Is.EqualTo(isAvailable));
            Assert.That(connection.Commands[0].Parameters["@service_id"], Is.EqualTo(7));
        });
    }

    private static Dictionary<string, object?> ServiceRow(
        int id,
        string name,
        bool isPremiumOnly,
        bool isAvailable) => new()
    {
        ["service_id"] = id,
        ["name"] = name,
        ["description"] = $"{name} description",
        ["category"] = "Practice",
        ["value"] = 9.99m,
        ["is_premium_only"] = isPremiumOnly,
        ["is_available"] = isAvailable
    };

    private sealed class TestServiceOrProductRepository : ServiceOrProductRepository
    {
        private readonly DbConnection _connection;

        public TestServiceOrProductRepository(IConfiguration configuration, DbConnection connection)
            : base(configuration)
        {
            _connection = connection;
        }

        protected override DbConnection CreateConnection() => _connection;
    }

    private sealed class ExposedServiceOrProductRepository : ServiceOrProductRepository
    {
        public ExposedServiceOrProductRepository(IConfiguration configuration)
            : base(configuration)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
    }
}
