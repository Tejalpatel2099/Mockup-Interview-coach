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
public class InterviewHistoryTests
{
    private const int TestCustomerId = 42;
    private const string TestUsername = "alice";

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static TestContextNUnit CreateContext(Mock<InterviewRequestService> requestsMock, bool authorize = true)
    {
        var ctx = new TestContextNUnit();
        ctx.Services.AddSingleton(requestsMock.Object);

        var authContext = ctx.AddAuthorization();
        if (authorize)
        {
            authContext.SetAuthorized(TestUsername, AuthorizationState.Authorized);
            authContext.SetClaims(new Claim(ClaimTypes.NameIdentifier, TestCustomerId.ToString()));
        }
        else
        {
            authContext.SetAuthorized(string.Empty, AuthorizationState.Unauthorized);
        }

        return ctx;
    }

    [Test]
    public void Render_EmptyState_ShowsNoInterviewsMessage()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<InterviewRequest>());

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<InterviewHistory>();

        Assert.That(cut.Markup, Does.Contain("No interviews yet"));
    }

    [Test]
    public void Render_WithSessions_ListsAllRequests()
    {
        var sessions = new List<InterviewRequest>
        {
            new() { Id = 1, CustomerId = TestCustomerId, CompanyName = "Microsoft", JobTitle = "SWE", CreatedAt = DateTime.UtcNow.AddDays(-1) },
            new() { Id = 2, CustomerId = TestCustomerId, CompanyName = "Snowflake", JobTitle = "Data Engineer", CreatedAt = DateTime.UtcNow }
        };
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(sessions);

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<InterviewHistory>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".history-row"), Has.Count.EqualTo(2));
            Assert.That(cut.Markup, Does.Contain("Microsoft"));
            Assert.That(cut.Markup, Does.Contain("Snowflake"));
            Assert.That(cut.Markup, Does.Contain("SWE"));
            Assert.That(cut.Markup, Does.Contain("Data Engineer"));
        });
    }

    [Test]
    public void Render_HistoryRow_LinksToPreparationPage()
    {
        var sessions = new List<InterviewRequest>
        {
            new() { Id = 7, CustomerId = TestCustomerId, CompanyName = "Acme", JobTitle = "Engineer", CreatedAt = DateTime.UtcNow }
        };
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(sessions);

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<InterviewHistory>();

        var row = cut.Find(".history-row");
        Assert.That(row.GetAttribute("href"), Is.EqualTo("/interviews/7/preparation"));
    }

    [Test]
    public void HelperMethods_HandleWhitespaceCompanyNames()
    {
        var companyInitial = InvokePrivateStatic<string>("CompanyInitial", " ");
        var logoUrl = InvokePrivateStatic<string>("LogoUrl", " ");

        Assert.Multiple(() =>
        {
            Assert.That(companyInitial, Is.EqualTo("?"));
            Assert.That(logoUrl, Is.EqualTo(string.Empty));
        });
    }

    private static T InvokePrivateStatic<T>(string methodName, params object[] arguments)
    {
        var method = typeof(InterviewHistory).GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static);
        return (T)method!.Invoke(null, arguments)!;
    }

    // Note: InterviewHistory uses the [Authorize] attribute (router-level) but does not wrap its
    // content in <AuthorizeView>. bUnit can't simulate router-level authorization, so an
    // "unauthorized" rendering test would be testing the router, not this component.

    // --- Filter tests ---

    private static List<InterviewRequest> ThreeSessions() => new()
    {
        new() { Id = 1, CustomerId = TestCustomerId, CompanyName = "Microsoft", JobTitle = "SWE",           CreatedAt = DateTime.UtcNow.AddDays(-2) },
        new() { Id = 2, CustomerId = TestCustomerId, CompanyName = "Snowflake", JobTitle = "Data Engineer", CreatedAt = DateTime.UtcNow.AddDays(-1) },
        new() { Id = 3, CustomerId = TestCustomerId, CompanyName = "Microsoft", JobTitle = "PM",            CreatedAt = DateTime.UtcNow }
    };

    [Test]
    public void Filter_FilterBarRendered_WhenSessionsExist()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ThreeSessions());

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<InterviewHistory>();

        Assert.That(cut.FindAll("select.filter-select"), Has.Count.EqualTo(2));
    }

    [Test]
    public void Filter_CompanyDropdown_PopulatesUniqueCompanies()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ThreeSessions());

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<InterviewHistory>();

        var options = cut.FindAll("select.filter-select")[0].QuerySelectorAll("option");
        // "All companies" + Microsoft + Snowflake = 3
        Assert.That(options, Has.Length.EqualTo(3));
        Assert.That(options.Select(o => o.TextContent), Does.Contain("Microsoft"));
        Assert.That(options.Select(o => o.TextContent), Does.Contain("Snowflake"));
    }

    [Test]
    public void Filter_ByCompany_NarrowsList()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ThreeSessions());

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<InterviewHistory>();

        cut.FindAll("select.filter-select")[0].Change("Microsoft");

        var rows = cut.FindAll(".history-row");
        Assert.That(rows, Has.Count.EqualTo(2));
        Assert.That(rows.Select(r => r.TextContent), Has.All.Contains("Microsoft"));
        Assert.That(rows.Select(r => r.TextContent), Has.None.Contains("Snowflake"));
    }

    [Test]
    public void Filter_SubtitleShowsFilteredCount()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ThreeSessions());

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<InterviewHistory>();

        cut.FindAll("select.filter-select")[0].Change("Microsoft");

        Assert.That(cut.Find(".history-header p").TextContent, Does.Contain("2 of 3"));
    }

    [Test]
    public void Filter_ClearButton_AppearsWhenFilterActive_AndResetsOnClick()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ThreeSessions());

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<InterviewHistory>();

        Assert.That(cut.FindAll("button.filter-clear"), Is.Empty, "Clear button should not appear without a filter");

        cut.FindAll("select.filter-select")[0].Change("Microsoft");
        Assert.That(cut.FindAll("button.filter-clear"), Has.Count.EqualTo(1), "Clear button should appear after filtering");

        cut.Find("button.filter-clear").Click();
        Assert.That(cut.FindAll(".history-row"), Has.Count.EqualTo(3), "All rows should return after clear");
        Assert.That(cut.FindAll("button.filter-clear"), Is.Empty, "Clear button should disappear after reset");
    }

    [Test]
    public void Filter_NoMatchingResults_ShowsNoResultsMessage()
    {
        var requests = new Mock<InterviewRequestService>(StubConfig());
        requests.Setup(r => r.GetRecentForCustomerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ThreeSessions());

        using var ctx = CreateContext(requests);
        var cut = ctx.Render<InterviewHistory>();

        cut.FindAll("select.filter-select")[0].Change("Snowflake");
        cut.FindAll("select.filter-select")[1].Change("PM"); // Snowflake has no PM

        Assert.That(cut.FindAll(".no-results"), Has.Count.EqualTo(1));
        Assert.That(cut.FindAll(".history-row"), Is.Empty);
    }
}
