using System.Data.Common;
using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;
using MockUp.Tests.Support;
using Moq;
using MySqlConnector;

namespace MockUp.Tests;

[TestFixture]
public class CustomerServiceUsageServiceTests
{
    private const int TestCustomerId = 1;
    private const int TestTierId = 2;

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    [Test]
    public void Constructor_WithValidConfiguration_DoesNotThrow()
    {
        var svcRepo = new Mock<ServiceOrProductRepository>(StubConfig());
        var tierSvc = new Mock<MySqlSubscriptionTierService>(StubConfig());
        var txSvc = new Mock<TransactionDirectoryService>(StubConfig());

        Assert.DoesNotThrow(() =>
            new CustomerServiceUsageService(StubConfig(), svcRepo.Object, tierSvc.Object, txSvc.Object));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_Throws()
    {
        var emptyConfig = new ConfigurationBuilder().Build();
        var svcRepo = new Mock<ServiceOrProductRepository>(StubConfig());
        var tierSvc = new Mock<MySqlSubscriptionTierService>(StubConfig());
        var txSvc = new Mock<TransactionDirectoryService>(StubConfig());

        Assert.Throws<InvalidOperationException>(() =>
            new CustomerServiceUsageService(emptyConfig, svcRepo.Object, tierSvc.Object, txSvc.Object));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var service = new ExposedCustomerServiceUsageService(
            StubConfig(),
            new Mock<ServiceOrProductRepository>(StubConfig()).Object,
            new Mock<MySqlSubscriptionTierService>(StubConfig()).Object,
            new Mock<TransactionDirectoryService>(StubConfig()).Object);

        using var connection = service.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public async Task GetTierIdAsync_ReturnsCustomerTierId()
    {
        var connection = new FakeDbConnection();
        connection.ScalarResults.Enqueue(3);
        var service = CreateTierLookupService(connection);

        var tierId = await service.GetTierIdForTestAsync(TestCustomerId);

        Assert.That(tierId, Is.EqualTo(3));
        Assert.That(connection.Commands[0].Parameters["@customer_id"], Is.EqualTo(TestCustomerId));
    }

    [TestCase(null)]
    [TestCase(typeof(DBNull))]
    public async Task GetTierIdAsync_DefaultsToFree_WhenCustomerMissing(object? scalar)
    {
        var connection = new FakeDbConnection();
        connection.ScalarResults.Enqueue(scalar is Type ? DBNull.Value : scalar);
        var service = CreateTierLookupService(connection);

        var tierId = await service.GetTierIdForTestAsync(TestCustomerId);

        Assert.That(tierId, Is.EqualTo(1));
    }

    [Test]
    public async Task GetDashboardDataAsync_OnlyReturnsActiveServices()
    {
        var sut = CreateService(
            services:
            [
                Service(1, "Job Listing Analysis", isAvailable: true),
                Service(2, "Voice Mock Interview", isAvailable: true),
                Service(3, "Discontinued Service", isAvailable: false)
            ],
            tiers: [Tier(TestTierId, "Limited")],
            usageCounts: new Dictionary<int, int>());

        var (result, _) = await sut.GetDashboardDataAsync(TestCustomerId);

        Assert.That(result, Has.Count.EqualTo(2));
        Assert.That(result.Select(s => s.Name), Does.Not.Contain("Discontinued Service"));
    }

    [Test]
    public async Task GetDashboardDataAsync_FallsBackToFreeTierName_WhenCustomerTierMissing()
    {
        var sut = CreateService(
            tierId: 99,
            services: [Service(1, "Job Listing Analysis")],
            tiers: [Tier(2, "Limited", limits: new Dictionary<int, int> { [1] = 5 })],
            usageCounts: new Dictionary<int, int>());

        var (result, tierName) = await sut.GetDashboardDataAsync(TestCustomerId);

        Assert.Multiple(() =>
        {
            Assert.That(tierName, Is.EqualTo("Free"));
            Assert.That(result[0].IsAccessible, Is.False);
            Assert.That(result[0].UnavailableReason, Is.EqualTo("Requires Limited"));
        });
    }

    [Test]
    public async Task GetDashboardDataAsync_IsAccessibleFalse_WhenTierHasNoLimitForService()
    {
        var sut = CreateService(
            services: [Service(1, "Voice Mock Interview")],
            tiers: [Tier(TestTierId, "Free")],
            usageCounts: new Dictionary<int, int>());

        var (result, _) = await sut.GetDashboardDataAsync(TestCustomerId);

        Assert.Multiple(() =>
        {
            Assert.That(result[0].IsAccessible, Is.False);
            Assert.That(result[0].CanRequestNow, Is.False);
            Assert.That(result[0].UnavailableReason, Is.EqualTo("Not available on your plan"));
        });
    }

    [Test]
    public async Task GetDashboardDataAsync_PopulatesUsedThisMonth_FromUsageCounts()
    {
        var sut = CreateService(
            services: [Service(1, "Job Listing Analysis")],
            tiers: [Tier(TestTierId, "Limited", limits: new Dictionary<int, int> { [1] = 10 })],
            usageCounts: new Dictionary<int, int> { [1] = 3 });

        var (result, _) = await sut.GetDashboardDataAsync(TestCustomerId);

        Assert.That(result[0].UsedThisMonth, Is.EqualTo(3));
    }

    [Test]
    public async Task GetDashboardDataAsync_SetsRequiredTierName_ToLowestTierGrantingAccess()
    {
        var sut = CreateService(
            services: [Service(1, "Voice Mock Interview")],
            tiers:
            [
                Tier(1, "Free", rank: 1),
                Tier(2, "Limited", rank: 2, limits: new Dictionary<int, int> { [1] = 5 })
            ],
            usageCounts: new Dictionary<int, int>());

        var (result, _) = await sut.GetDashboardDataAsync(TestCustomerId);

        Assert.That(result[0].RequiredTierName, Is.EqualTo("Limited"));
    }

    [Test]
    public async Task GetDashboardDataAsync_WhenMonthlyLimitReached_DisablesRequest()
    {
        var sut = CreateService(
            services: [Service(1, "Job Listing Analysis")],
            tiers: [Tier(TestTierId, "Limited", limits: new Dictionary<int, int> { [1] = 2 })],
            usageCounts: new Dictionary<int, int> { [1] = 2 });

        var (result, _) = await sut.GetDashboardDataAsync(TestCustomerId);

        Assert.Multiple(() =>
        {
            Assert.That(result[0].CanRequestNow, Is.False);
            Assert.That(result[0].RemainingThisMonth, Is.EqualTo(0));
            Assert.That(result[0].UnavailableReason, Is.EqualTo("Monthly limit reached"));
        });
    }

    [Test]
    public async Task GetDashboardDataAsync_WithUnlimitedLimit_AllowsRequest()
    {
        var sut = CreateService(
            services: [Service(1, "Job Listing Analysis")],
            tiers: [Tier(TestTierId, "Premium", limits: new Dictionary<int, int> { [1] = -1 })],
            usageCounts: new Dictionary<int, int> { [1] = 99 });

        var (result, _) = await sut.GetDashboardDataAsync(TestCustomerId);

        Assert.Multiple(() =>
        {
            Assert.That(result[0].CanRequestNow, Is.True);
            Assert.That(result[0].RemainingThisMonth, Is.EqualTo(-1));
            Assert.That(result[0].UnavailableReason, Is.Empty);
        });
    }

    [Test]
    public async Task GetInterviewServiceOptionsAsync_ReturnsAllServicesOrderedById()
    {
        var sut = CreateService(
            services:
            [
                Service(6, "Progress Tracking Summary"),
                Service(4, "Voice Mock Interview"),
                Service(2, "Company Brief"),
                Service(1, "Job Listing Analysis"),
                Service(5, "Feedback Report"),
                Service(3, "Interview Plan"),
                Service(8, "Practice Answer Feedback")
            ],
            tiers: [Tier(TestTierId, "Limited", limits: new Dictionary<int, int> { [1] = 1, [2] = 1, [3] = 1, [4] = 1, [5] = 1, [6] = 1, [8] = 5 })],
            usageCounts: new Dictionary<int, int>());

        var (result, tierName) = await sut.GetInterviewServiceOptionsAsync(TestCustomerId);

        Assert.Multiple(() =>
        {
            Assert.That(tierName, Is.EqualTo("Limited"));
            Assert.That(result.Select(option => option.ServiceId), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }));
        });
    }

    [Test]
    public async Task GetInterviewServiceOptionsAsync_ExcludesPracticeAnswerFeedback()
    {
        var sut = CreateService(
            services:
            [
                Service(1, "Job Summary"),
                Service(7, "Resume Talking Points"),
                Service(InterviewPrepServiceIds.PracticeAnswerFeedback, "Practice Answer Feedback")
            ],
            tiers: [Tier(TestTierId, "Limited", limits: new Dictionary<int, int> { [1] = 1, [7] = 1, [8] = 5 })],
            usageCounts: new Dictionary<int, int>());

        var (result, _) = await sut.GetInterviewServiceOptionsAsync(TestCustomerId);

        Assert.That(result.Select(option => option.ServiceId), Is.EqualTo(new[] { 1, 7 }));
    }

    [Test]
    public async Task GetInterviewServiceOptionsAsync_IncludesInactiveServiceWithReason()
    {
        var sut = CreateService(
            services: [Service(1, "Job Listing Analysis", isAvailable: false)],
            tiers: [Tier(TestTierId, "Limited", limits: new Dictionary<int, int> { [1] = 1 })],
            usageCounts: new Dictionary<int, int>());

        var (result, _) = await sut.GetInterviewServiceOptionsAsync(TestCustomerId);

        Assert.Multiple(() =>
        {
            Assert.That(result[0].IsAccessible, Is.False);
            Assert.That(result[0].CanRequestNow, Is.False);
            Assert.That(result[0].UnavailableReason, Is.EqualTo("Not available"));
        });
    }

    [Test]
    public async Task GetServiceAvailabilityAsync_ForPracticeFeedback_UsesTierLimitAndMonthlyUsage()
    {
        var sut = CreateService(
            services: [Service(InterviewPrepServiceIds.PracticeAnswerFeedback, "Practice Answer Feedback")],
            tiers: [Tier(TestTierId, "Limited", limits: new Dictionary<int, int> { [8] = 5 })],
            usageCounts: new Dictionary<int, int> { [8] = 2 });

        var (service, tierName) = await sut.GetServiceAvailabilityAsync(
            TestCustomerId,
            InterviewPrepServiceIds.PracticeAnswerFeedback);

        Assert.Multiple(() =>
        {
            Assert.That(tierName, Is.EqualTo("Limited"));
            Assert.That(service, Is.Not.Null);
            Assert.That(service!.ServiceId, Is.EqualTo(8));
            Assert.That(service.MonthlyLimit, Is.EqualTo(5));
            Assert.That(service.UsedThisMonth, Is.EqualTo(2));
            Assert.That(service.RemainingThisMonth, Is.EqualTo(3));
            Assert.That(service.CanRequestNow, Is.True);
        });
    }

    [Test]
    public async Task GetServiceAvailabilityAsync_ForPracticeFeedback_DisablesWhenLimitReached()
    {
        var sut = CreateService(
            services: [Service(InterviewPrepServiceIds.PracticeAnswerFeedback, "Practice Answer Feedback")],
            tiers: [Tier(TestTierId, "Limited", limits: new Dictionary<int, int> { [8] = 2 })],
            usageCounts: new Dictionary<int, int> { [8] = 2 });

        var (service, _) = await sut.GetServiceAvailabilityAsync(
            TestCustomerId,
            InterviewPrepServiceIds.PracticeAnswerFeedback);

        Assert.Multiple(() =>
        {
            Assert.That(service, Is.Not.Null);
            Assert.That(service!.CanRequestNow, Is.False);
            Assert.That(service.UnavailableReason, Is.EqualTo("Monthly limit reached"));
        });
    }

    [Test]
    public async Task GetServiceAvailabilityAsync_ForPracticeFeedback_AllowsUnlimited()
    {
        var sut = CreateService(
            services: [Service(InterviewPrepServiceIds.PracticeAnswerFeedback, "Practice Answer Feedback")],
            tiers: [Tier(TestTierId, "Premium", limits: new Dictionary<int, int> { [8] = -1 })],
            usageCounts: new Dictionary<int, int> { [8] = 99 });

        var (service, _) = await sut.GetServiceAvailabilityAsync(
            TestCustomerId,
            InterviewPrepServiceIds.PracticeAnswerFeedback);

        Assert.Multiple(() =>
        {
            Assert.That(service, Is.Not.Null);
            Assert.That(service!.CanRequestNow, Is.True);
            Assert.That(service.RemainingThisMonth, Is.EqualTo(-1));
            Assert.That(service.UnavailableReason, Is.Empty);
        });
    }

    [Test]
    public async Task GetServiceAvailabilityAsync_ForPracticeFeedback_DisablesUnavailableService()
    {
        var sut = CreateService(
            services: [Service(InterviewPrepServiceIds.PracticeAnswerFeedback, "Practice Answer Feedback", isAvailable: false)],
            tiers: [Tier(TestTierId, "Limited", limits: new Dictionary<int, int> { [8] = 5 })],
            usageCounts: new Dictionary<int, int>());

        var (service, _) = await sut.GetServiceAvailabilityAsync(
            TestCustomerId,
            InterviewPrepServiceIds.PracticeAnswerFeedback);

        Assert.Multiple(() =>
        {
            Assert.That(service, Is.Not.Null);
            Assert.That(service!.CanRequestNow, Is.False);
            Assert.That(service.UnavailableReason, Is.EqualTo("Not available"));
        });
    }

    [Test]
    public async Task GetServiceAvailabilityAsync_ForPracticeFeedback_DisablesWhenTierHasNoLimit()
    {
        var sut = CreateService(
            services: [Service(InterviewPrepServiceIds.PracticeAnswerFeedback, "Practice Answer Feedback")],
            tiers: [Tier(TestTierId, "Limited")],
            usageCounts: new Dictionary<int, int>());

        var (service, _) = await sut.GetServiceAvailabilityAsync(
            TestCustomerId,
            InterviewPrepServiceIds.PracticeAnswerFeedback);

        Assert.Multiple(() =>
        {
            Assert.That(service, Is.Not.Null);
            Assert.That(service!.CanRequestNow, Is.False);
            Assert.That(service.UnavailableReason, Is.EqualTo("Not available on your plan"));
        });
    }

    [Test]
    public async Task GetServiceAvailabilityAsync_ReturnsNull_WhenServiceMissing()
    {
        var sut = CreateService(
            services: [Service(1, "Job Summary")],
            tiers: [Tier(TestTierId, "Limited", limits: new Dictionary<int, int> { [1] = 1 })],
            usageCounts: new Dictionary<int, int>());

        var (service, tierName) = await sut.GetServiceAvailabilityAsync(TestCustomerId, 999);

        Assert.Multiple(() =>
        {
            Assert.That(service, Is.Null);
            Assert.That(tierName, Is.EqualTo("Limited"));
        });
    }

    private static TierLookupCustomerServiceUsageService CreateTierLookupService(FakeDbConnection connection)
        => new(
            StubConfig(),
            new Mock<ServiceOrProductRepository>(StubConfig()).Object,
            new Mock<MySqlSubscriptionTierService>(StubConfig()).Object,
            new Mock<TransactionDirectoryService>(StubConfig()).Object,
            connection);

    private static TestableCustomerServiceUsageService CreateService(
        IReadOnlyList<ServiceOrProduct> services,
        IReadOnlyList<SubscriptionTier> tiers,
        IReadOnlyDictionary<int, int> usageCounts,
        int tierId = TestTierId)
    {
        var svcRepo = new Mock<ServiceOrProductRepository>(StubConfig());
        svcRepo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(services);

        var tierSvc = new Mock<MySqlSubscriptionTierService>(StubConfig());
        tierSvc.Setup(t => t.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(tiers);

        var txSvc = new Mock<TransactionDirectoryService>(StubConfig());
        txSvc.Setup(t => t.GetMonthlyUsageCountsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(usageCounts);

        return new TestableCustomerServiceUsageService(StubConfig(), svcRepo.Object, tierSvc.Object, txSvc.Object, tierId);
    }

    private static ServiceOrProduct Service(int id, string name, bool isAvailable = true) => new()
    {
        Id = id,
        Name = name,
        Description = $"{name} description",
        Category = "Practice",
        Value = 4.99m,
        IsAvailable = isAvailable
    };

    private static SubscriptionTier Tier(
        int id,
        string name,
        int rank = 1,
        Dictionary<int, int>? limits = null) => new()
    {
        Id = id,
        Name = name,
        TierRank = rank,
        ServiceMonthlyLimits = limits ?? new Dictionary<int, int>()
    };

    private sealed class TestableCustomerServiceUsageService : CustomerServiceUsageService
    {
        private readonly int _tierId;

        public TestableCustomerServiceUsageService(
            IConfiguration config,
            ServiceOrProductRepository svcRepo,
            MySqlSubscriptionTierService tierSvc,
            TransactionDirectoryService txSvc,
            int tierId)
            : base(config, svcRepo, tierSvc, txSvc)
        {
            _tierId = tierId;
        }

        protected override Task<int> GetTierIdAsync(int customerId, CancellationToken cancellationToken)
            => Task.FromResult(_tierId);
    }

    private sealed class TierLookupCustomerServiceUsageService : CustomerServiceUsageService
    {
        private readonly DbConnection _connection;

        public TierLookupCustomerServiceUsageService(
            IConfiguration config,
            ServiceOrProductRepository svcRepo,
            MySqlSubscriptionTierService tierSvc,
            TransactionDirectoryService txSvc,
            DbConnection connection)
            : base(config, svcRepo, tierSvc, txSvc)
        {
            _connection = connection;
        }

        public Task<int> GetTierIdForTestAsync(int customerId) => base.GetTierIdAsync(customerId, CancellationToken.None);

        protected override DbConnection CreateConnection() => _connection;
    }

    private sealed class ExposedCustomerServiceUsageService : CustomerServiceUsageService
    {
        public ExposedCustomerServiceUsageService(
            IConfiguration config,
            ServiceOrProductRepository svcRepo,
            MySqlSubscriptionTierService tierSvc,
            TransactionDirectoryService txSvc)
            : base(config, svcRepo, tierSvc, txSvc)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
    }
}
