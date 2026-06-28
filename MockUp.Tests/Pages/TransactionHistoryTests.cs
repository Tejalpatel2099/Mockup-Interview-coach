using System.Reflection;
using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MockUp.Components.Pages;
using MockUp.Models;
using MockUp.Services;
using Moq;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]
public class TransactionHistoryTests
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
        IReadOnlyList<Transaction> transactions,
        IReadOnlyList<ServiceOrProduct> services,
        Customer? customer = null,
        string? nameIdentifier = null,
        string username = TestUsername)
    {
        var ctx = new TestContextNUnit();

        var txMock = new Mock<TransactionDirectoryService>(StubConfig());
        txMock.Setup(t => t.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(transactions);
        ctx.Services.AddSingleton(txMock.Object);

        var serviceMock = new Mock<ServiceOrProductRepository>(StubConfig());
        serviceMock.Setup(s => s.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(services);
        ctx.Services.AddSingleton(serviceMock.Object);

        var profileMock = new Mock<CustomerProfileService>(StubConfig());
        profileMock.Setup(p => p.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(customer);
        ctx.Services.AddSingleton(profileMock.Object);

        var authContext = ctx.AddAuthorization();
        authContext.SetAuthorized(username, AuthorizationState.Authorized);

        var claims = new List<Claim>();
        if (nameIdentifier is not null)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, nameIdentifier));
        }

        authContext.SetClaims(claims.ToArray());
        return ctx;
    }

    [Test]
    public void Render_EmptyTransactions_ShowsEmptyState()
    {
        using var ctx = CreateContext(
            Array.Empty<Transaction>(),
            Array.Empty<ServiceOrProduct>(),
            new Customer { Id = TestCustomerId, TierId = 1 },
            TestCustomerId.ToString());

        var cut = ctx.Render<TransactionHistory>();

        Assert.That(cut.Markup, Does.Contain("You haven't used any services yet"));
    }

    [Test]
    public void Render_EmptyTransactions_ShowsStartInterviewLink()
    {
        using var ctx = CreateContext(
            Array.Empty<Transaction>(),
            Array.Empty<ServiceOrProduct>(),
            new Customer { Id = TestCustomerId, TierId = 1 },
            TestCustomerId.ToString());

        var cut = ctx.Render<TransactionHistory>();

        Assert.That(cut.Find(".empty-state-cta").GetAttribute("href"), Is.EqualTo("/interviews/new"));
    }

    [Test]
    public void Render_DisplaysHeaderAndBackLink()
    {
        using var ctx = CreateContext(
            Array.Empty<Transaction>(),
            Array.Empty<ServiceOrProduct>(),
            new Customer { Id = TestCustomerId, TierId = 1 },
            TestCustomerId.ToString());

        var cut = ctx.Render<TransactionHistory>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Transaction History"));
            Assert.That(cut.Markup, Does.Contain("A record of every service"));
            Assert.That(cut.Find(".btn-back-dashboard").GetAttribute("href"), Is.EqualTo("/dashboard"));
            Assert.That(cut.Find(".btn-back-dashboard").TextContent, Does.Contain("Back to Dashboard"));
        });
    }

    [Test]
    public void Render_ShowsSidebarIdentity_AndTransactionsLinkIsActive()
    {
        using var ctx = CreateContext(
            Array.Empty<Transaction>(),
            Array.Empty<ServiceOrProduct>(),
            new Customer { Id = TestCustomerId, TierId = 2 },
            TestCustomerId.ToString(),
            " alice ");

        var cut = ctx.Render<TransactionHistory>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".sidebar-link.active").GetAttribute("href"), Is.EqualTo("/transactions"));
            Assert.That(cut.Find(".sidebar-avatar").TextContent.Trim(), Is.EqualTo("A"));
            Assert.That(cut.Markup, Does.Contain("Limited"));
            Assert.That(cut.Markup, Does.Contain("Log out"));
        });
    }

    [Test]
    public void Render_WithTransactions_ShowsSortedRows_AndSummary()
    {
        var now = DateTime.UtcNow;
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = TestCustomerId, ServiceOrProductId = 1, TransactionDate = now.AddDays(-2), TierAtTime = "Free" },
            new() { Id = 2, CustomerId = TestCustomerId, ServiceOrProductId = 2, TransactionDate = now.AddHours(-1), TierAtTime = "Premium" },
            new() { Id = 3, CustomerId = 999, ServiceOrProductId = 3, TransactionDate = now, TierAtTime = "Limited" }
        };
        var services = new List<ServiceOrProduct>
        {
            new() { Id = 1, Name = "Job Listing Analysis" },
            new() { Id = 2, Name = "Voice Mock Interview" }
        };

        using var ctx = CreateContext(
            transactions,
            services,
            new Customer { Id = TestCustomerId, TierId = 3 },
            TestCustomerId.ToString());

        var cut = ctx.Render<TransactionHistory>();
        var rows = cut.FindAll("tbody tr");

        Assert.Multiple(() =>
        {
            Assert.That(rows, Has.Count.EqualTo(2));
            Assert.That(rows[0].TextContent, Does.Contain("Voice Mock Interview"));
            Assert.That(rows[1].TextContent, Does.Contain("Job Listing Analysis"));
            Assert.That(cut.Markup, Does.Contain("tier-free"));
            Assert.That(cut.Markup, Does.Contain("tier-premium"));
            Assert.That(cut.Markup, Does.Contain("Total:"));
            Assert.That(cut.Markup, Does.Contain("Showing:"));
            Assert.That(cut.Markup, Does.Contain("This month:"));
        });
    }

    [Test]
    public void Render_WithUnknownServiceId_ShowsFallbackServiceName()
    {
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = TestCustomerId, ServiceOrProductId = 99, TransactionDate = DateTime.UtcNow, TierAtTime = "Free" }
        };

        using var ctx = CreateContext(
            transactions,
            Array.Empty<ServiceOrProduct>(),
            new Customer { Id = TestCustomerId, TierId = 1 },
            TestCustomerId.ToString());

        var cut = ctx.Render<TransactionHistory>();

        Assert.That(cut.Markup, Does.Contain("Service #99"));
    }

    [Test]
    public void Render_WithUnknownTierId_DefaultsSidebarTierToFree()
    {
        using var ctx = CreateContext(
            Array.Empty<Transaction>(),
            Array.Empty<ServiceOrProduct>(),
            new Customer { Id = TestCustomerId, TierId = 99 },
            TestCustomerId.ToString());

        var cut = ctx.Render<TransactionHistory>();

        Assert.That(cut.Markup, Does.Contain("Free"));
    }

    [Test]
    public void Render_WithMissingProfile_KeepsDefaultSidebarTier()
    {
        using var ctx = CreateContext(
            Array.Empty<Transaction>(),
            Array.Empty<ServiceOrProduct>(),
            customer: null,
            nameIdentifier: TestCustomerId.ToString());

        var cut = ctx.Render<TransactionHistory>();

        Assert.That(cut.Markup, Does.Contain("Free"));
    }

    [Test]
    public void Render_WithInvalidCustomerClaim_SkipsLoadingData_AndShowsEmptyState()
    {
        using var ctx = CreateContext(
            new List<Transaction>
            {
                new() { Id = 1, CustomerId = TestCustomerId, ServiceOrProductId = 1, TransactionDate = DateTime.UtcNow, TierAtTime = "Free" }
            },
            new List<ServiceOrProduct>
            {
                new() { Id = 1, Name = "Job Listing Analysis" }
            },
            new Customer { Id = TestCustomerId, TierId = 1 },
            nameIdentifier: "not-an-int");

        var cut = ctx.Render<TransactionHistory>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("You haven't used any services yet"));
            Assert.That(cut.FindAll("tbody tr"), Is.Empty);
        });
    }

    [Test]
    public void Filters_ByTierAndService_ThenClears()
    {
        var now = DateTime.UtcNow;
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = TestCustomerId, ServiceOrProductId = 1, TransactionDate = now, TierAtTime = "Free" },
            new() { Id = 2, CustomerId = TestCustomerId, ServiceOrProductId = 2, TransactionDate = now.AddMinutes(-5), TierAtTime = "Premium" }
        };
        var services = new List<ServiceOrProduct>
        {
            new() { Id = 1, Name = "Job Listing Analysis" },
            new() { Id = 2, Name = "Voice Mock Interview" }
        };

        using var ctx = CreateContext(
            transactions,
            services,
            new Customer { Id = TestCustomerId, TierId = 1 },
            TestCustomerId.ToString());

        var cut = ctx.Render<TransactionHistory>();
        var selects = cut.FindAll(".filter-select");

        selects[0].Change("Limited");
        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("No transactions match your filter."));
            Assert.That(cut.Find(".btn-clear-filter").TextContent, Does.Contain("Clear"));
        });

        cut.Find(".empty-state-cta").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(2));
            Assert.That(cut.FindAll(".btn-clear-filter"), Is.Empty);
        });

        selects = cut.FindAll(".filter-select");
        selects[1].Change("Voice Mock Interview");

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1));
            Assert.That(cut.Markup, Does.Contain("Voice Mock Interview"));
        });

        cut.Find(".btn-clear-filter").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(2));
            Assert.That(cut.FindAll(".btn-clear-filter"), Is.Empty);
        });
    }

    [Test]
    public void PrivateHelpers_CoverUsernameInitial_AndTierClass()
    {
        Assert.Multiple(() =>
        {
            Assert.That(InvokeStatic<string>(nameof(TransactionHistory), "UsernameInitial", " alice "), Is.EqualTo("A"));
            Assert.That(InvokeStatic<string>(nameof(TransactionHistory), "UsernameInitial", " "), Is.EqualTo("?"));
            Assert.That(InvokeStatic<string>(nameof(TransactionHistory), "GetTierClass", "Free"), Is.EqualTo("tier-free"));
            Assert.That(InvokeStatic<string>(nameof(TransactionHistory), "GetTierClass", "Limited"), Is.EqualTo("tier-limited"));
            Assert.That(InvokeStatic<string>(nameof(TransactionHistory), "GetTierClass", "Premium"), Is.EqualTo("tier-premium"));
            Assert.That(InvokeStatic<string>(nameof(TransactionHistory), "GetTierClass", "Enterprise"), Is.EqualTo("tier-free"));
        });
    }

    private static T InvokeStatic<T>(string typeName, string methodName, params object?[] args)
    {
        var type = typeof(TransactionHistory);
        Assert.That(type.Name, Is.EqualTo(typeName));

        var method = type.GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.That(method, Is.Not.Null, $"Expected private static method {methodName}.");

        return (T)method!.Invoke(null, args)!;
    }
}
