using System.Data.Common;
using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;
using MockUp.Tests.Support;
using MySqlConnector;

namespace MockUp.Tests;

[TestFixture]
public class MySqlSubscriptionTierServiceTests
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
        var config = StubConfig();

        Assert.DoesNotThrow(() => new MySqlSubscriptionTierService(config));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => new MySqlSubscriptionTierService(config));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var service = new ExposedMySqlSubscriptionTierService(StubConfig());

        using var connection = service.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public void OrderByTierRank_UsesRankPriceThenId()
    {
        var tiers = new[]
        {
            new SubscriptionTier { Id = 3, TierRank = 2, MonthlyPrice = 19.99m },
            new SubscriptionTier { Id = 2, TierRank = 1, MonthlyPrice = 9.99m },
            new SubscriptionTier { Id = 1, TierRank = 1, MonthlyPrice = 0m }
        };

        var ordered = MySqlSubscriptionTierService.OrderByTierRank(tiers);

        Assert.That(ordered.Select(tier => tier.Id), Is.EqualTo(new[] { 1, 2, 3 }));
    }

    [Test]
    public async Task GetAllAsync_OrdersTiersByRank()
    {
        var service = new FakeTierService(StubConfig(), SeedTiers(), SeedLimits());

        var tiers = await service.GetAllAsync();

        Assert.That(tiers.Select(t => t.Id), Is.EqualTo(new[] { 1, 2, 3 }));
    }

    [Test]
    public async Task GetAllAsync_PopulatesFlattenedLimitFields()
    {
        var service = new FakeTierService(StubConfig(), SeedTiers(), SeedLimits());

        var tier = (await service.GetAllAsync()).First(t => t.Id == 2);

        Assert.Multiple(() =>
        {
            Assert.That(tier.MaxJobAnalyses, Is.EqualTo(10));
            Assert.That(tier.MaxCompanyBriefs, Is.EqualTo(5));
            Assert.That(tier.MaxVoiceInterviews, Is.EqualTo(3));
            Assert.That(tier.FeedbackLevel, Is.EqualTo("Standard"));
        });
    }

    [Test]
    public async Task GetAllAsync_LoadsTiersAndLimitsFromDatabase()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([
            TierRow(3, "Premium", 19.99m, tierRank: 3, isPopular: true, isPreselected: false, feedbackLevel: "Detailed"),
            TierRow(1, "Free", 0m, tierRank: 1, isPopular: false, isPreselected: true, feedbackLevel: "Basic")
        ]);
        connection.ReaderResults.Enqueue([
            LimitRow(1, 1, 2),
            LimitRow(1, 2, 1),
            LimitRow(1, 4, 0),
            LimitRow(1, 8, 2),
            LimitRow(1, 99, 8),
            LimitRow(3, 1, -1),
            LimitRow(3, 8, -1),
            LimitRow(999, 1, 5)
        ]);
        var service = new DbBackedTierService(StubConfig(), connection);

        var tiers = await service.GetAllAsync();

        Assert.That(tiers.Select(tier => tier.Id), Is.EqualTo(new[] { 1, 3 }));
        Assert.Multiple(() =>
        {
            Assert.That(tiers[0].Name, Is.EqualTo("Free"));
            Assert.That(tiers[0].Description, Is.EqualTo("Free tier"));
            Assert.That(tiers[0].IsPopular, Is.False);
            Assert.That(tiers[0].IsPreselected, Is.True);
            Assert.That(tiers[0].MaxJobAnalyses, Is.EqualTo(2));
            Assert.That(tiers[0].MaxCompanyBriefs, Is.EqualTo(1));
            Assert.That(tiers[0].MaxVoiceInterviews, Is.EqualTo(0));
            Assert.That(tiers[0].ServiceMonthlyLimits[8], Is.EqualTo(2));
            Assert.That(tiers[0].ServiceMonthlyLimits[99], Is.EqualTo(8));
            Assert.That(tiers[1].MaxJobAnalyses, Is.EqualTo(-1));
            Assert.That(tiers[1].GetMonthlyLimitForService(8), Is.EqualTo(-1));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("FROM subscription_tiers"));
            Assert.That(connection.Commands[1].CommandText, Does.Contain("FROM tier_service_limits"));
        });
    }

    [Test]
    public async Task GetByIdAsync_ReturnsTierWithServiceLimits()
    {
        var service = new FakeTierService(StubConfig(), SeedTiers(), SeedLimits());

        var tier = await service.GetByIdAsync(3);

        Assert.That(tier, Is.Not.Null);
        Assert.That(tier!.GetMonthlyLimitForService(1), Is.EqualTo(-1));
        Assert.That(tier.GetMonthlyLimitForService(4), Is.EqualTo(-1));
    }

    [Test]
    public async Task GetServiceLimitsAsync_MapsRowsAndWritesTierParameter()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([
            LimitRow(2, 1, 10),
            LimitRow(2, 4, 3, isPremiumOnly: true, isAvailable: false)
        ]);
        var service = new DbBackedTierService(StubConfig(), connection);

        var limits = await service.GetServiceLimitsAsync(2);

        Assert.That(limits, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(limits[0].TierId, Is.EqualTo(2));
            Assert.That(limits[0].Service.Id, Is.EqualTo(1));
            Assert.That(limits[0].Service.Name, Is.EqualTo("Service 1"));
            Assert.That(limits[0].Service.Description, Is.EqualTo("Service 1 description"));
            Assert.That(limits[0].Service.Category, Is.EqualTo("Practice"));
            Assert.That(limits[0].Service.Value, Is.EqualTo(9.99m));
            Assert.That(limits[0].Service.IsPremiumOnly, Is.False);
            Assert.That(limits[0].Service.IsAvailable, Is.True);
            Assert.That(limits[0].MonthlyLimit, Is.EqualTo(10));
            Assert.That(limits[1].Service.IsPremiumOnly, Is.True);
            Assert.That(limits[1].Service.IsAvailable, Is.False);
            Assert.That(connection.Commands[0].Parameters["@tier_id"], Is.EqualTo(2));
        });
    }

    [Test]
    public async Task GetMonthlyLimitAsync_ReturnsTheConfiguredQuota()
    {
        var service = new FakeTierService(StubConfig(), SeedTiers(), SeedLimits());

        var limit = await service.GetMonthlyLimitAsync(1, 2);

        Assert.That(limit, Is.EqualTo(1));
    }

    [Test]
    public async Task GetMonthlyLimitAsync_ReturnsZero_WhenServiceIsNotAssigned()
    {
        var service = new FakeTierService(StubConfig(), SeedTiers(), SeedLimits());

        var limit = await service.GetMonthlyLimitAsync(1, 999);

        Assert.That(limit, Is.EqualTo(0));
    }

    private static List<SubscriptionTier> SeedTiers() => new()
    {
        new()
        {
            Id = 3,
            Name = "Premium",
            MonthlyPrice = 19.99m,
            TierRank = 3,
            FeedbackLevel = "Detailed"
        },
        new()
        {
            Id = 1,
            Name = "Free",
            MonthlyPrice = 0m,
            TierRank = 1,
            FeedbackLevel = "Basic"
        },
        new()
        {
            Id = 2,
            Name = "Limited",
            MonthlyPrice = 9.99m,
            TierRank = 2,
            FeedbackLevel = "Standard"
        }
    };

    private static List<TierServiceLimit> SeedLimits() => new()
    {
        new()
        {
            TierId = 1,
            Service = new ServiceOrProduct { Id = 1, Name = "Job Listing Analysis" },
            MonthlyLimit = 2
        },
        new()
        {
            TierId = 1,
            Service = new ServiceOrProduct { Id = 2, Name = "Company Research Brief" },
            MonthlyLimit = 1
        },
        new()
        {
            TierId = 1,
            Service = new ServiceOrProduct { Id = 4, Name = "Voice Mock Interview Session" },
            MonthlyLimit = 0
        },
        new()
        {
            TierId = 2,
            Service = new ServiceOrProduct { Id = 1, Name = "Job Listing Analysis" },
            MonthlyLimit = 10
        },
        new()
        {
            TierId = 2,
            Service = new ServiceOrProduct { Id = 2, Name = "Company Research Brief" },
            MonthlyLimit = 5
        },
        new()
        {
            TierId = 2,
            Service = new ServiceOrProduct { Id = 4, Name = "Voice Mock Interview Session" },
            MonthlyLimit = 3
        },
        new()
        {
            TierId = 3,
            Service = new ServiceOrProduct { Id = 1, Name = "Job Listing Analysis" },
            MonthlyLimit = -1
        },
        new()
        {
            TierId = 3,
            Service = new ServiceOrProduct { Id = 2, Name = "Company Research Brief" },
            MonthlyLimit = -1
        },
        new()
        {
            TierId = 3,
            Service = new ServiceOrProduct { Id = 4, Name = "Voice Mock Interview Session" },
            MonthlyLimit = -1
        },
        new()
        {
            TierId = 3,
            Service = new ServiceOrProduct { Id = 8, Name = "Practice Answer Feedback" },
            MonthlyLimit = -1
        }
    };

    private static Dictionary<string, object?> TierRow(
        int id,
        string name,
        decimal monthlyPrice,
        int tierRank,
        bool isPopular,
        bool isPreselected,
        string feedbackLevel) => new()
    {
        ["tier_id"] = id,
        ["tier_name"] = name,
        ["description"] = $"{name} tier",
        ["monthly_price"] = monthlyPrice,
        ["is_popular"] = isPopular,
        ["is_preselected"] = isPreselected,
        ["feedback_level"] = feedbackLevel,
        ["tier_rank"] = tierRank
    };

    private static Dictionary<string, object?> LimitRow(
        int tierId,
        int serviceId,
        int monthlyLimit,
        bool isPremiumOnly = false,
        bool isAvailable = true) => new()
    {
        ["tier_id"] = tierId,
        ["service_id"] = serviceId,
        ["name"] = $"Service {serviceId}",
        ["description"] = $"Service {serviceId} description",
        ["category"] = "Practice",
        ["value"] = 9.99m,
        ["is_premium_only"] = isPremiumOnly,
        ["is_available"] = isAvailable,
        ["monthly_limit"] = monthlyLimit
    };

    private sealed class FakeTierService : MySqlSubscriptionTierService
    {
        private readonly IReadOnlyList<SubscriptionTier> _tiers;
        private readonly IReadOnlyList<TierServiceLimit> _limits;

        public FakeTierService(
            IConfiguration configuration,
            IReadOnlyList<SubscriptionTier> tiers,
            IReadOnlyList<TierServiceLimit> limits)
            : base(configuration)
        {
            _tiers = tiers;
            _limits = limits;
        }

        protected override Task<IReadOnlyList<SubscriptionTier>> LoadTiersAsync(CancellationToken cancellationToken)
            => Task.FromResult(_tiers);

        protected override Task<IReadOnlyList<TierServiceLimit>> LoadAllTierServiceLimitsAsync(CancellationToken cancellationToken)
            => Task.FromResult(_limits);

        public override Task<IReadOnlyList<TierServiceLimit>> GetServiceLimitsAsync(int tierId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<TierServiceLimit>>(_limits.Where(limit => limit.TierId == tierId).ToList());
    }

    private sealed class DbBackedTierService : MySqlSubscriptionTierService
    {
        private readonly DbConnection _connection;

        public DbBackedTierService(IConfiguration configuration, DbConnection connection)
            : base(configuration)
        {
            _connection = connection;
        }

        protected override DbConnection CreateConnection() => _connection;
    }

    private sealed class ExposedMySqlSubscriptionTierService : MySqlSubscriptionTierService
    {
        public ExposedMySqlSubscriptionTierService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
    }
}
