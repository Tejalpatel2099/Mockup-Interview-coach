using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MockUp.Components.Pages;
using MockUp.Models;
using MockUp.Services;
using Moq;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]
public class AdminTransactionsTests
{
    private static readonly IReadOnlyList<ServiceOrProduct> DefaultServices =
    [
        new ServiceOrProduct { Id = 2, Name = "Company Brief" },
        new ServiceOrProduct { Id = 3, Name = "Elevator Pitch" }
    ];

    private static TestContextNUnit CreateContext(
        IReadOnlyList<Transaction> transactions,
        IReadOnlyList<ServiceOrProduct>? services = null)
    {
        var ctx = new TestContextNUnit();

        var mock = new Mock<TransactionDirectoryService>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
            })
            .Build());
        mock.Setup(t => t.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(transactions);
        ctx.Services.AddSingleton(mock.Object);

        var serviceMock = new Mock<ServiceOrProductRepository>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
            })
            .Build());
        serviceMock.Setup(s => s.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(services ?? DefaultServices);
        ctx.Services.AddSingleton(serviceMock.Object);

        var auth = ctx.AddAuthorization();
        auth.SetAuthorized("admin", AuthorizationState.Authorized);
        auth.SetRoles("Admin");

        return ctx;
    }

    [Test]
    public void Render_EmptyList_ShowsPendingMessageWithoutServiceFilterGroup()
    {
        using var ctx = CreateContext(Array.Empty<Transaction>());
        var cut = ctx.Render<AdminTransactions>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("No transactions recorded yet"));
            Assert.That(cut.Markup, Does.Not.Contain("By Service"));
            Assert.That(cut.FindAll("#txFilter"), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Render_WithTransactions_RendersAllRowsAndServiceNames()
    {
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = 5, ServiceOrProductId = 2, TransactionDate = new DateTime(2026, 05, 25), ValueAtTime = 4.99m, TierAtTime = "Free" },
            new() { Id = 2, CustomerId = 7, ServiceOrProductId = 3, TransactionDate = new DateTime(2026, 05, 24), ValueAtTime = 14.99m, TierAtTime = "Premium" }
        };

        using var ctx = CreateContext(transactions);
        var cut = ctx.Render<AdminTransactions>();

        var dataRows = cut.FindAll("tbody tr").Where(r => !r.ClassList.Contains("admin-empty-row")).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(dataRows, Has.Count.EqualTo(2));
            Assert.That(cut.Markup, Does.Contain("Company Brief"));
            Assert.That(cut.Markup, Does.Contain("Elevator Pitch"));
            Assert.That(cut.Markup, Does.Contain("Free"));
            Assert.That(cut.Markup, Does.Contain("Premium"));
            Assert.That(cut.Markup, Does.Contain("2026-05-25"));
            Assert.That(cut.Markup, Does.Not.Contain("result(s)"));
        });
    }

    [Test]
    public void Render_WithUnknownServiceId_FallsBackToNumericLabel()
    {
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = 5, ServiceOrProductId = 99, TransactionDate = DateTime.UtcNow, ValueAtTime = 4.99m, TierAtTime = "Free" }
        };

        using var ctx = CreateContext(transactions, DefaultServices);
        var cut = ctx.Render<AdminTransactions>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("#99"));
            Assert.That(cut.Markup, Does.Not.Contain("By Service"));
        });
    }

    [Test]
    public void Render_FilteredByTier_ShowsMatchingRowsAndCount()
    {
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = 5, ServiceOrProductId = 2, TransactionDate = DateTime.UtcNow, ValueAtTime = 4.99m, TierAtTime = "Free" },
            new() { Id = 2, CustomerId = 7, ServiceOrProductId = 3, TransactionDate = DateTime.UtcNow, ValueAtTime = 14.99m, TierAtTime = "Premium" }
        };

        using var ctx = CreateContext(transactions);
        var cut = ctx.Render<AdminTransactions>();

        cut.Find("#txFilter").TriggerEvent("oninput", new ChangeEventArgs { Value = "tier:Premium" });

        var dataRows = cut.FindAll("tbody tr").Where(r => !r.ClassList.Contains("admin-empty-row")).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(dataRows, Has.Count.EqualTo(1));
            Assert.That(cut.Markup, Does.Contain("1 result(s)"));
            Assert.That(cut.Markup, Does.Contain("Premium"));
            Assert.That(cut.Markup, Does.Not.Contain("No transactions match this filter."));
        });
    }

    [Test]
    public void Render_FilteredByService_ShowsMatchingRowsAndOptions()
    {
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = 5, ServiceOrProductId = 2, TransactionDate = DateTime.UtcNow, ValueAtTime = 4.99m, TierAtTime = "Free" },
            new() { Id = 2, CustomerId = 7, ServiceOrProductId = 3, TransactionDate = DateTime.UtcNow, ValueAtTime = 14.99m, TierAtTime = "Premium" }
        };

        using var ctx = CreateContext(transactions);
        var cut = ctx.Render<AdminTransactions>();

        Assert.That(cut.Markup, Does.Contain("By Service"));

        cut.Find("#txFilter").TriggerEvent("oninput", new ChangeEventArgs { Value = "svc:2" });

        var dataRows = cut.FindAll("tbody tr").Where(r => !r.ClassList.Contains("admin-empty-row")).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(dataRows, Has.Count.EqualTo(1));
            Assert.That(cut.Markup, Does.Contain("Company Brief"));
            Assert.That(cut.Markup, Does.Contain("1 result(s)"));
        });
    }

    [Test]
    public void Render_FilteredToNoMatches_ShowsFilteredEmptyState()
    {
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = 5, ServiceOrProductId = 2, TransactionDate = DateTime.UtcNow, ValueAtTime = 4.99m, TierAtTime = "Free" }
        };

        using var ctx = CreateContext(transactions);
        var cut = ctx.Render<AdminTransactions>();

        cut.Find("#txFilter").TriggerEvent("oninput", new ChangeEventArgs { Value = "tier:Limited" });

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("0 result(s)"));
            Assert.That(cut.Markup, Does.Contain("No transactions match this filter."));
            Assert.That(cut.FindAll("tbody tr.admin-empty-row"), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Render_WithUnexpectedFilterValue_FallsBackToAllTransactions()
    {
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = 5, ServiceOrProductId = 2, TransactionDate = DateTime.UtcNow, ValueAtTime = 4.99m, TierAtTime = "Free" },
            new() { Id = 2, CustomerId = 7, ServiceOrProductId = 3, TransactionDate = DateTime.UtcNow, ValueAtTime = 14.99m, TierAtTime = "Premium" }
        };

        using var ctx = CreateContext(transactions);
        var cut = ctx.Render<AdminTransactions>();

        cut.Find("#txFilter").TriggerEvent("oninput", new ChangeEventArgs { Value = "unexpected-filter" });

        var dataRows = cut.FindAll("tbody tr").Where(r => !r.ClassList.Contains("admin-empty-row")).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(dataRows, Has.Count.EqualTo(2));
            Assert.That(cut.Markup, Does.Contain("2 result(s)"));
        });
    }

    [Test]
    public void Render_ShowsTableHeaders()
    {
        using var ctx = CreateContext(Array.Empty<Transaction>());
        var cut = ctx.Render<AdminTransactions>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("ID"));
            Assert.That(cut.Markup, Does.Contain("Customer"));
            Assert.That(cut.Markup, Does.Contain("Service / Product"));
            Assert.That(cut.Markup, Does.Contain("Date"));
            Assert.That(cut.Markup, Does.Contain("Tier at Time"));
            Assert.That(cut.Markup, Does.Contain("Value/Cost"));
        });
    }
}
