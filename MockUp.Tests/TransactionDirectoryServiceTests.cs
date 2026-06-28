using System.Data.Common;
using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;
using MockUp.Tests.Support;
using MySqlConnector;

namespace MockUp.Tests;

[TestFixture]
public class TransactionDirectoryServiceTests
{
    private static readonly DateTime MonthStart = new(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime MonthEnd = MonthStart.AddMonths(1);

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    [Test]
    public void Constructor_WithValidConfiguration_DoesNotThrow()
    {
        Assert.DoesNotThrow(() => new TransactionDirectoryService(StubConfig()));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => new TransactionDirectoryService(config));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var service = new ExposedTransactionDirectoryService(StubConfig());

        using var connection = service.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public async Task GetAllAsync_MapsTransactions()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([
            TransactionRow(10, 7, 1, 21, "Free"),
            TransactionRow(11, 8, 4, null, "Premium")
        ]);
        var service = new TestTransactionDirectoryService(StubConfig(), connection);

        var transactions = await service.GetAllAsync();

        Assert.That(transactions, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(transactions[0].Id, Is.EqualTo(10));
            Assert.That(transactions[0].CustomerId, Is.EqualTo(7));
            Assert.That(transactions[0].ServiceOrProductId, Is.EqualTo(1));
            Assert.That(transactions[0].InterviewRequestId, Is.EqualTo(21));
            Assert.That(transactions[0].QuantityUsed, Is.EqualTo(2));
            Assert.That(transactions[0].ValueAtTime, Is.EqualTo(12.50m));
            Assert.That(transactions[0].TierAtTime, Is.EqualTo("Free"));
            Assert.That(transactions[1].InterviewRequestId, Is.Null);
            Assert.That(connection.Commands[0].CommandText, Does.Contain("ORDER BY transaction_date DESC"));
        });
    }

    [Test]
    public async Task GetCountAsync_ConvertsScalarToInt()
    {
        var connection = new FakeDbConnection();
        connection.ScalarResults.Enqueue(42L);
        var service = new TestTransactionDirectoryService(StubConfig(), connection);

        var count = await service.GetCountAsync();

        Assert.That(count, Is.EqualTo(42));
        Assert.That(connection.Commands[0].CommandText, Does.Contain("COUNT(*)"));
    }

    [Test]
    public async Task CreateBatchAsync_WithEmptyList_DoesNotOpenConnection()
    {
        var connection = new FakeDbConnection();
        var service = new TestTransactionDirectoryService(StubConfig(), connection);

        await service.CreateBatchAsync([]);

        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands, Is.Empty);
            Assert.That(connection.Transaction, Is.Null);
        });
    }

    [Test]
    public async Task CreateBatchAsync_InsertsRowsAndCommits()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(1);
        connection.NonQueryResults.Enqueue(1);
        var service = new TestTransactionDirectoryService(StubConfig(), connection);
        var transactions = new[]
        {
            new Transaction
            {
                CustomerId = 7,
                ServiceOrProductId = 1,
                InterviewRequestId = 21,
                TransactionDate = MonthStart,
                QuantityUsed = 1,
                ValueAtTime = 9.99m,
                TierAtTime = "Free"
            },
            new Transaction
            {
                CustomerId = 7,
                ServiceOrProductId = 4,
                InterviewRequestId = null,
                TransactionDate = MonthStart.AddDays(1),
                QuantityUsed = 2,
                ValueAtTime = 19.99m,
                TierAtTime = "Premium"
            }
        };

        await service.CreateBatchAsync(transactions);

        Assert.Multiple(() =>
        {
            Assert.That(connection.Transaction, Is.Not.Null);
            Assert.That(connection.Transaction!.Committed, Is.True);
            Assert.That(connection.Commands, Has.Count.EqualTo(2));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("INSERT INTO transactions"));
            Assert.That(connection.Commands[0].Parameters["@customer_id"], Is.EqualTo(7));
            Assert.That(connection.Commands[0].Parameters["@interview_request_id"], Is.EqualTo(21));
            Assert.That(connection.Commands[1].Parameters["@interview_request_id"], Is.EqualTo(DBNull.Value));
            Assert.That(connection.Commands[1].Parameters["@tier_at_time"], Is.EqualTo("Premium"));
        });
    }

    [Test]
    public async Task GetByInterviewRequestIdAsync_WritesParameterAndMapsRows()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([TransactionRow(12, 7, 2, 99, "Limited")]);
        var service = new TestTransactionDirectoryService(StubConfig(), connection);

        var transactions = await service.GetByInterviewRequestIdAsync(99);

        Assert.Multiple(() =>
        {
            Assert.That(transactions, Has.Count.EqualTo(1));
            Assert.That(transactions[0].InterviewRequestId, Is.EqualTo(99));
            Assert.That(connection.Commands[0].Parameters["@interview_request_id"], Is.EqualTo(99));
        });
    }

    [Test]
    public async Task GetMonthlyUsageCountsAsync_MapsUsageRowsAndWritesDateWindow()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([
            new Dictionary<string, object?> { ["service_id"] = 1, ["usage_count"] = 3L },
            new Dictionary<string, object?> { ["service_id"] = 4, ["usage_count"] = 1L }
        ]);
        var service = new TestTransactionDirectoryService(StubConfig(), connection);

        var counts = await service.GetMonthlyUsageCountsAsync(7);

        Assert.Multiple(() =>
        {
            Assert.That(counts[1], Is.EqualTo(3));
            Assert.That(counts[4], Is.EqualTo(1));
            Assert.That(connection.Commands[0].Parameters["@customer_id"], Is.EqualTo(7));
            Assert.That(connection.Commands[0].Parameters["@month_start"], Is.TypeOf<DateTime>());
            Assert.That(connection.Commands[0].Parameters["@next_month"], Is.TypeOf<DateTime>());
        });
    }

    [Test]
    public void GroupMonthlyUsageByService_GroupsTransactionsForCurrentMonthOnly()
    {
        var transactions = new List<Transaction>
        {
            new() { CustomerId = 7, ServiceOrProductId = 1, TransactionDate = new DateTime(2026, 5, 3, 12, 0, 0, DateTimeKind.Utc) },
            new() { CustomerId = 7, ServiceOrProductId = 1, TransactionDate = new DateTime(2026, 5, 8, 12, 0, 0, DateTimeKind.Utc) },
            new() { CustomerId = 7, ServiceOrProductId = 4, TransactionDate = new DateTime(2026, 5, 10, 12, 0, 0, DateTimeKind.Utc) },
            new() { CustomerId = 8, ServiceOrProductId = 1, TransactionDate = new DateTime(2026, 5, 10, 12, 0, 0, DateTimeKind.Utc) },
            new() { CustomerId = 7, ServiceOrProductId = 2, TransactionDate = new DateTime(2026, 4, 30, 12, 0, 0, DateTimeKind.Utc) }
        };

        var counts = TransactionDirectoryService.GroupMonthlyUsageByService(transactions, 7, MonthStart, MonthEnd);

        Assert.Multiple(() =>
        {
            Assert.That(counts[1], Is.EqualTo(2));
            Assert.That(counts[4], Is.EqualTo(1));
            Assert.That(counts.ContainsKey(2), Is.False);
        });
    }

    [Test]
    public void GroupMonthlyUsageByService_EmptyList_ReturnsEmptyDictionary()
    {
        var counts = TransactionDirectoryService.GroupMonthlyUsageByService([], 7, MonthStart, MonthEnd);

        Assert.That(counts, Is.Empty);
    }

    [Test]
    public void GroupMonthlyUsageByService_NoMatchingCustomer_ReturnsEmptyDictionary()
    {
        var transactions = new List<Transaction>
        {
            new() { CustomerId = 99, ServiceOrProductId = 1, TransactionDate = new DateTime(2026, 5, 5, 12, 0, 0, DateTimeKind.Utc) },
            new() { CustomerId = 88, ServiceOrProductId = 2, TransactionDate = new DateTime(2026, 5, 6, 12, 0, 0, DateTimeKind.Utc) }
        };

        var counts = TransactionDirectoryService.GroupMonthlyUsageByService(transactions, 7, MonthStart, MonthEnd);

        Assert.That(counts, Is.Empty);
    }

    [Test]
    public void GroupMonthlyUsageByService_AllTransactionsOutsideDateRange_ReturnsEmptyDictionary()
    {
        var transactions = new List<Transaction>
        {
            new() { CustomerId = 7, ServiceOrProductId = 1, TransactionDate = new DateTime(2026, 4, 15, 12, 0, 0, DateTimeKind.Utc) },
            new() { CustomerId = 7, ServiceOrProductId = 2, TransactionDate = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc) }
        };

        var counts = TransactionDirectoryService.GroupMonthlyUsageByService(transactions, 7, MonthStart, MonthEnd);

        Assert.That(counts, Is.Empty);
    }

    [Test]
    public void GroupMonthlyUsageByService_SingleTransactionForOneService_ReturnsCountOfOne()
    {
        var transactions = new List<Transaction>
        {
            new() { CustomerId = 7, ServiceOrProductId = 3, TransactionDate = new DateTime(2026, 5, 15, 10, 0, 0, DateTimeKind.Utc) }
        };

        var counts = TransactionDirectoryService.GroupMonthlyUsageByService(transactions, 7, MonthStart, MonthEnd);

        Assert.Multiple(() =>
        {
            Assert.That(counts, Has.Count.EqualTo(1));
            Assert.That(counts[3], Is.EqualTo(1));
        });
    }

    [Test]
    public void GroupMonthlyUsageByService_MultipleServicesUsedMultipleTimes_CountsEachCorrectly()
    {
        var transactions = new List<Transaction>
        {
            new() { CustomerId = 7, ServiceOrProductId = 1, TransactionDate = new DateTime(2026, 5, 1, 1, 0, 0, DateTimeKind.Utc) },
            new() { CustomerId = 7, ServiceOrProductId = 1, TransactionDate = new DateTime(2026, 5, 2, 1, 0, 0, DateTimeKind.Utc) },
            new() { CustomerId = 7, ServiceOrProductId = 1, TransactionDate = new DateTime(2026, 5, 3, 1, 0, 0, DateTimeKind.Utc) },
            new() { CustomerId = 7, ServiceOrProductId = 2, TransactionDate = new DateTime(2026, 5, 4, 1, 0, 0, DateTimeKind.Utc) },
            new() { CustomerId = 7, ServiceOrProductId = 2, TransactionDate = new DateTime(2026, 5, 5, 1, 0, 0, DateTimeKind.Utc) }
        };

        var counts = TransactionDirectoryService.GroupMonthlyUsageByService(transactions, 7, MonthStart, MonthEnd);

        Assert.Multiple(() =>
        {
            Assert.That(counts, Has.Count.EqualTo(2));
            Assert.That(counts[1], Is.EqualTo(3));
            Assert.That(counts[2], Is.EqualTo(2));
        });
    }

    [Test]
    public void GroupMonthlyUsageByService_TransactionOnMonthStartBoundary_IsIncluded()
    {
        var transactions = new List<Transaction>
        {
            new() { CustomerId = 7, ServiceOrProductId = 1, TransactionDate = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc) }
        };

        var counts = TransactionDirectoryService.GroupMonthlyUsageByService(transactions, 7, MonthStart, MonthEnd);

        Assert.That(counts[1], Is.EqualTo(1));
    }

    [Test]
    public void GroupMonthlyUsageByService_TransactionOnMonthEndBoundary_IsExcluded()
    {
        var transactions = new List<Transaction>
        {
            new() { CustomerId = 7, ServiceOrProductId = 1, TransactionDate = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc) }
        };

        var counts = TransactionDirectoryService.GroupMonthlyUsageByService(transactions, 7, MonthStart, MonthEnd);

        Assert.That(counts, Is.Empty);
    }

    [Test]
    public void GroupMonthlyUsageByService_IgnoresDifferentCustomerSameMonth()
    {
        var transactions = new List<Transaction>
        {
            new() { CustomerId = 7, ServiceOrProductId = 1, TransactionDate = new DateTime(2026, 5, 10, 12, 0, 0, DateTimeKind.Utc) },
            new() { CustomerId = 8, ServiceOrProductId = 1, TransactionDate = new DateTime(2026, 5, 10, 12, 0, 0, DateTimeKind.Utc) },
            new() { CustomerId = 9, ServiceOrProductId = 1, TransactionDate = new DateTime(2026, 5, 10, 12, 0, 0, DateTimeKind.Utc) }
        };

        var counts = TransactionDirectoryService.GroupMonthlyUsageByService(transactions, 7, MonthStart, MonthEnd);

        Assert.Multiple(() =>
        {
            Assert.That(counts, Has.Count.EqualTo(1));
            Assert.That(counts[1], Is.EqualTo(1));
        });
    }

    private static Dictionary<string, object?> TransactionRow(
        int id,
        int customerId,
        int serviceId,
        int? interviewRequestId,
        string tierAtTime) => new()
    {
        ["transaction_id"] = id,
        ["customer_id"] = customerId,
        ["service_id"] = serviceId,
        ["interview_request_id"] = interviewRequestId,
        ["transaction_date"] = MonthStart.AddDays(id),
        ["quantity_used"] = 2,
        ["value_at_time"] = 12.50m,
        ["tier_at_time"] = tierAtTime
    };

    private sealed class TestTransactionDirectoryService : TransactionDirectoryService
    {
        private readonly DbConnection _connection;

        public TestTransactionDirectoryService(IConfiguration configuration, DbConnection connection)
            : base(configuration)
        {
            _connection = connection;
        }

        protected override DbConnection CreateConnection() => _connection;
    }

    private sealed class ExposedTransactionDirectoryService : TransactionDirectoryService
    {
        public ExposedTransactionDirectoryService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
    }
}
