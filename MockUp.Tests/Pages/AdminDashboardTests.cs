using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MockUp.Components.Pages;
using MockUp.Services;
using Moq;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]
public class AdminDashboardTests
{
    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static TestContextNUnit CreateContext(int customerCount, int transactionCount)
    {
        var ctx = new TestContextNUnit();

        var customers = new Mock<CustomerDirectoryService>(StubConfig());
        customers.Setup(c => c.GetCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(customerCount);
        ctx.Services.AddSingleton(customers.Object);

        var transactions = new Mock<TransactionDirectoryService>(StubConfig());
        transactions.Setup(t => t.GetCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(transactionCount);
        ctx.Services.AddSingleton(transactions.Object);

        var auth = ctx.AddAuthorization();
        auth.SetAuthorized("admin", AuthorizationState.Authorized);
        auth.SetRoles("Admin");

        return ctx;
    }

    /// <summary>
    /// Verifies that when the system has no data, the admin dashboard still renders correctly
    /// </summary>
    [Test]
    public void Render_ShowsZeroCounts_ForEmptySystem()
    {
        using var ctx = CreateContext(customerCount: 0, transactionCount: 0);
        var cut = ctx.Render<AdminDashboard>();

        // Async OnInitializedAsync runs the count fetches; wait for the post-init render.
        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Total Customers"));
            Assert.That(cut.Markup, Does.Contain("Total Transactions"));
        }, timeout: TimeSpan.FromSeconds(2));

        Assert.That(cut.FindAll(".admin-stat-number"), Has.Count.GreaterThanOrEqualTo(2));
    }
    
    /// <summary>
    /// Verifies that the admin dashboard correctly displays real data values when service return actual counts 
    /// </summary>
    [Test]
    public void Render_ShowsRealCounts_FromService()
    {
        using var ctx = CreateContext(customerCount: 31, transactionCount: 12);
        var cut = ctx.Render<AdminDashboard>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("31"));
            Assert.That(cut.Markup, Does.Contain("12"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    /// <summary>
    /// Verifies admin dashboard page displays the correct header/title ensuing the component renders the expected page structure 
    /// </summary>
    [Test]
    public void Render_DisplaysAdminDashboardHeader()
    {
        using var ctx = CreateContext(customerCount: 0, transactionCount: 0);
        var cut = ctx.Render<AdminDashboard>();

        Assert.That(cut.Markup, Does.Contain("Admin Dashboard"));
    }
}