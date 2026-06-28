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
public class AdminCustomersTests
{
    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static TestContextNUnit CreateContext(
        IReadOnlyList<Customer> customers,
        IReadOnlyList<SubscriptionTier>? tiers = null)
    {
        var ctx = new TestContextNUnit();

        var customersMock = new Mock<CustomerDirectoryService>(StubConfig());
        customersMock.Setup(c => c.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(customers);
        ctx.Services.AddSingleton(customersMock.Object);

        var tierMock = new Mock<MySqlSubscriptionTierService>(StubConfig());
        tierMock.Setup(t => t.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            tiers ?? new List<SubscriptionTier>
            {
                new() { Id = 1, Name = "Free", TierRank = 1 },
                new() { Id = 2, Name = "Limited", TierRank = 2 },
                new() { Id = 3, Name = "Premium", TierRank = 3 }
            });
        ctx.Services.AddSingleton(tierMock.Object);

        var auth = ctx.AddAuthorization();
        auth.SetAuthorized("admin", AuthorizationState.Authorized);
        auth.SetRoles("Admin");

        return ctx;
    }

    [Test]
    public void Render_EmptyCustomerList_ShowsEmptyStateRow()
    {
        using var ctx = CreateContext(Array.Empty<Customer>());
        var cut = ctx.Render<AdminCustomers>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("No customers yet."));
            Assert.That(cut.FindAll("tbody tr.admin-empty-row"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Render_WithCustomers_ListsRowsWithUsernameEmailTierAndCreatedDate()
    {
        var createdAt = new DateTime(2026, 05, 25, 12, 30, 0, DateTimeKind.Utc);
        var customers = new List<Customer>
        {
            new() { Id = 1, Username = "alice", Email = "alice@example.com", TierId = 1, CreatedAt = createdAt },
            new() { Id = 2, Username = "bob", Email = "bob@example.com", TierId = 3, CreatedAt = createdAt }
        };

        using var ctx = CreateContext(customers);
        var cut = ctx.Render<AdminCustomers>();

        var dataRows = cut.FindAll("tbody tr").Where(row => !row.ClassList.Contains("admin-empty-row")).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(dataRows, Has.Count.EqualTo(2));
            Assert.That(cut.Markup, Does.Contain("alice"));
            Assert.That(cut.Markup, Does.Contain("bob"));
            Assert.That(cut.Markup, Does.Contain("alice@example.com"));
            Assert.That(cut.Markup, Does.Contain("bob@example.com"));
            Assert.That(cut.Markup, Does.Contain("Free"));
            Assert.That(cut.Markup, Does.Contain("Premium"));
            Assert.That(cut.Markup, Does.Contain("2026-05-25"));
        });
    }

    [Test]
    public void Render_UnknownTierId_FallsBackToUnknownLabel()
    {
        var customers = new List<Customer>
        {
            new() { Id = 1, Username = "alice", Email = "a@e.com", TierId = 999, CreatedAt = DateTime.UtcNow }
        };

        using var ctx = CreateContext(customers);
        var cut = ctx.Render<AdminCustomers>();

        Assert.That(cut.Markup, Does.Contain("Unknown"));
    }

    [Test]
    public void Render_DoesNotShowFilterControls()
    {
        var customers = new List<Customer>
        {
            new() { Id = 1, Username = "alice", Email = "alice@example.com", TierId = 1, CreatedAt = DateTime.UtcNow }
        };

        using var ctx = CreateContext(customers);
        var cut = ctx.Render<AdminCustomers>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".filter-row"), Is.Empty);
            Assert.That(cut.FindAll(".filter-select"), Is.Empty);
            Assert.That(cut.FindAll("select"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("Showing"));
        });
    }

    [Test]
    public void Render_ShowsTableHeaders()
    {
        using var ctx = CreateContext(Array.Empty<Customer>());
        var cut = ctx.Render<AdminCustomers>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Username"));
            Assert.That(cut.Markup, Does.Contain("Email"));
            Assert.That(cut.Markup, Does.Contain("Tier"));
            Assert.That(cut.Markup, Does.Contain("Created"));
        });
    }
}
