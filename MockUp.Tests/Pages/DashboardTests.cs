using System.Security.Claims;
using System.Reflection;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MockUp.Components.Pages;
using MockUp.Models;
using MockUp.Services;
using Moq;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]
public class DashboardTests
{
    private const int TestCustomerId = 42;
    private const string TestUsername = "alice";

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static TestContextNUnit CreateContext(
        Mock<InterviewRequestService>? requestsMock = null,
        Mock<CustomerServiceUsageService>? serviceUsageMock = null,
        bool authorize = true,
        string username = TestUsername,
        string? claimValue = null)
    {
        var ctx = new TestContextNUnit();

        var mock = requestsMock ?? new Mock<InterviewRequestService>(StubConfig());
        ctx.Services.AddSingleton(mock.Object);

        if (serviceUsageMock is null)
        {
            var serviceRepo = new Mock<ServiceOrProductRepository>(StubConfig());
            var tierService = new Mock<MySqlSubscriptionTierService>(StubConfig());
            var transactionService = new Mock<TransactionDirectoryService>(StubConfig());
            serviceUsageMock = new Mock<CustomerServiceUsageService>(
                StubConfig(),
                serviceRepo.Object,
                tierService.Object,
                transactionService.Object);
            serviceUsageMock.Setup(s => s.GetDashboardDataAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((Array.Empty<ServiceAvailability>(), "Free"));
        }
        ctx.Services.AddSingleton(serviceUsageMock.Object);

        var authContext = ctx.AddAuthorization();
        if (authorize)
        {
            authContext.SetAuthorized(username, AuthorizationState.Authorized);
            claimValue ??= TestCustomerId.ToString();
            authContext.SetClaims([new Claim(ClaimTypes.NameIdentifier, claimValue)]);
        }
        else
        {
            authContext.SetAuthorized(string.Empty, AuthorizationState.Unauthorized);
        }

        return ctx;
    }

    [Test]
    public void Render_ShowsGreetingWithUsername()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetCountForCustomerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(0);
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<InterviewRequest>());

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<Dashboard>();

        Assert.That(cut.Markup, Does.Contain("Hey " + TestUsername));
    }

    [Test]
    public void Render_ShowsZeroSessions_ForNewCustomer()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetCountForCustomerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(0);
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<InterviewRequest>());

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<Dashboard>();

        // Stat card shows the real count
        Assert.That(cut.Find(".stats-grid").TextContent, Does.Contain("0"));
        // Empty-state CTA is visible
        Assert.That(cut.Markup, Does.Contain("No interviews yet"));
    }

    [Test]
    public void Render_ShowsRealSessionCount_AfterSubmissions()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetCountForCustomerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(5);
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<InterviewRequest>
            {
                new() { Id = 1, CustomerId = TestCustomerId, CompanyName = "Snowflake", JobTitle = "SWE", CreatedAt = DateTime.UtcNow }
            });

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<Dashboard>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".stats-grid").TextContent, Does.Contain("5"));
            Assert.That(cut.Markup, Does.Contain("Snowflake"));
            Assert.That(cut.Markup, Does.Contain("SWE"));
        });
    }

    [Test]
    public void Render_RecentSessionRow_LinksToPreparationPage()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetCountForCustomerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(1);
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<InterviewRequest>
            {
                new() { Id = 99, CustomerId = TestCustomerId, CompanyName = "Microsoft", JobTitle = "Engineer", CreatedAt = DateTime.UtcNow }
            });

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<Dashboard>();

        var row = cut.Find(".session-row");
        Assert.That(row.GetAttribute("href"), Is.EqualTo("/interviews/99/preparation"));
    }

    [Test]
    public void Render_SidebarLinks_PointToCorrectRoutes()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetCountForCustomerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(0);
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<InterviewRequest>());

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<Dashboard>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("href=\"/interviews/new\""));
            Assert.That(cut.Markup, Does.Contain("href=\"/interviews/history\""));
        });
    }

    [Test]
    public void Render_NotAuthorized_DoesNotShowDashboardContent()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());

        using var ctx = CreateContext(requests, authorize: false);
        var cut = ctx.Render<Dashboard>();

        // AuthorizeView hides the rendered DOM elements when no user is authorized.
        // (The CSS class names still appear in the <style> block, so we assert on elements, not strings.)
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".stats-grid"), Is.Empty);
            Assert.That(cut.FindAll(".session-row"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("Hey " + TestUsername));
        });
    }

    [Test]
    public void Render_WithServiceCatalog_ShowsAllAvailabilityStates()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetCountForCustomerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(1);
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new InterviewRequest
                {
                    Id = 10,
                    CustomerId = TestCustomerId,
                    CompanyName = "Acme",
                    JobTitle = "Engineer",
                    CreatedAt = new DateTime(2026, 5, 25, 0, 0, 0, DateTimeKind.Utc)
                }
            ]);

        var serviceUsage = new Mock<CustomerServiceUsageService>(
            StubConfig(),
            new Mock<ServiceOrProductRepository>(StubConfig()).Object,
            new Mock<MySqlSubscriptionTierService>(StubConfig()).Object,
            new Mock<TransactionDirectoryService>(StubConfig()).Object);
        serviceUsage.Setup(s => s.GetDashboardDataAsync(TestCustomerId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((
            [
                new ServiceAvailability
                {
                    ServiceId = 1,
                    Name = "Unlimited Access",
                    Description = "No monthly cap.",
                    Category = "Prep",
                    IsAccessible = true,
                    MonthlyLimit = -1,
                    UsedThisMonth = 0
                },
                new ServiceAvailability
                {
                    ServiceId = 2,
                    Name = "Metered Access",
                    Description = "Usage tracked monthly.",
                    Category = "Practice",
                    IsAccessible = true,
                    MonthlyLimit = 10,
                    UsedThisMonth = 3
                },
                new ServiceAvailability
                {
                    ServiceId = 3,
                    Name = "Premium Only",
                    Description = "Upgrade needed.",
                    Category = "Coaching",
                    IsAccessible = false,
                    MonthlyLimit = 0,
                    UsedThisMonth = 0,
                    RequiredTierName = "Premium"
                },
                new ServiceAvailability
                {
                    ServiceId = 4,
                    Name = "Unavailable Service",
                    Description = "Not on plan.",
                    Category = "Mock",
                    IsAccessible = false,
                    MonthlyLimit = 0,
                    UsedThisMonth = 0,
                    RequiredTierName = string.Empty
                },
                new ServiceAvailability
                {
                    ServiceId = 5,
                    Name = "Zero Allowance",
                    Description = "No remaining quota.",
                    Category = "Review",
                    IsAccessible = true,
                    MonthlyLimit = 0,
                    UsedThisMonth = 0
                }
            ],
            "Limited"));

        using var ctx = CreateContext(requests, serviceUsage);
        var cut = ctx.Render<Dashboard>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Available Services"));
            Assert.That(cut.Markup, Does.Contain("Limited plan"));
            Assert.That(cut.Markup, Does.Contain("Unlimited Access"));
            Assert.That(cut.Markup, Does.Contain("Metered Access"));
            Assert.That(cut.Markup, Does.Contain("Premium Only"));
            Assert.That(cut.Markup, Does.Contain("Unavailable Service"));
            Assert.That(cut.Markup, Does.Contain("Zero Allowance"));
            Assert.That(cut.Markup, Does.Contain("Requires Premium"));
            Assert.That(cut.Markup, Does.Contain("Not available on your plan"));
            Assert.That(cut.Markup, Does.Contain("Unlimited"));
            Assert.That(cut.Markup, Does.Contain("7 of 10 remaining this month"));
            Assert.That(cut.Markup, Does.Contain("width: 30%"));
            Assert.That(cut.Markup, Does.Contain("0 of 0 remaining this month"));
        });
    }

    [Test]
    public void Render_WithInvalidCustomerId_SkipsDataLoads()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        var serviceUsage = new Mock<CustomerServiceUsageService>(
            StubConfig(),
            new Mock<ServiceOrProductRepository>(StubConfig()).Object,
            new Mock<MySqlSubscriptionTierService>(StubConfig()).Object,
            new Mock<TransactionDirectoryService>(StubConfig()).Object);

        using var ctx = CreateContext(requests, serviceUsage, claimValue: "not-an-int");
        var cut = ctx.Render<Dashboard>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("No interviews yet"));
            Assert.That(cut.Markup, Does.Not.Contain("Available Services"));
        });

        requests.Verify(r => r.GetCountForCustomerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        requests.Verify(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        serviceUsage.Verify(s => s.GetDashboardDataAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public void HelperMethods_HandleEdgeCases()
    {
        Assert.Multiple(() =>
        {
            Assert.That(InvokePrivateStatic<int>("UsageBarPercent", new ServiceAvailability { MonthlyLimit = 0, UsedThisMonth = 3 }), Is.EqualTo(0));
            Assert.That(InvokePrivateStatic<int>("UsageBarPercent", new ServiceAvailability { MonthlyLimit = 8, UsedThisMonth = 2 }), Is.EqualTo(25));
            Assert.That(InvokePrivateStatic<string>("CompanyInitial", "   "), Is.EqualTo("?"));
            Assert.That(InvokePrivateStatic<string>("UsernameInitial", "   "), Is.EqualTo("?"));
            Assert.That(InvokePrivateStatic<string>("LogoUrl", "   "), Is.EqualTo(string.Empty));
            Assert.That(InvokePrivateStatic<string>("LogoUrl", "Acme Inc"), Does.Contain("acmeinc.com"));
        });
    }

    private static T InvokePrivateStatic<T>(string methodName, params object[] arguments)
    {
        var method = typeof(Dashboard).GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static);
        return (T)method!.Invoke(null, arguments)!;
    }
}
