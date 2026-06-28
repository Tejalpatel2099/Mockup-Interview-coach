using System.Security.Claims;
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
public class TiersTests
{
    private const int TestCustomerId = 42;
    private const string TestUsername = "alice";

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static List<ServiceOrProduct> SeedServices() => new()
    {
        new() { Id = 1, Name = "Job Analysis", Description = "Role breakdown", Category = "Planning", Value = 0m, IsAvailable = true },
        new() { Id = 2, Name = "Company Brief", Description = "Company research", Category = "Planning", Value = 0m, IsAvailable = true },
        new() { Id = 3, Name = "Voice Interview", Description = "Practice interview", Category = "Practice", Value = 0m, IsAvailable = true },
        new() { Id = 4, Name = "Hidden Service", Description = "Should not render", Category = "Other", Value = 0m, IsAvailable = false }
    };

    private static List<SubscriptionTier> SeedTiers() => new()
    {
        new()
        {
            Id = 1,
            Name = "Free",
            MonthlyPrice = 0m,
            IsPopular = false,
            IsPreselected = false,
            TierRank = 1,
            Description = "A simple way to get started",
            FeedbackLevel = "Basic",
            ServiceMonthlyLimits =
            {
                [1] = 2,
                [2] = 1,
                [3] = 0
            }
        },
        new()
        {
            Id = 2,
            Name = "Limited",
            MonthlyPrice = 9.99m,
            IsPopular = true,
            IsPreselected = true,
            TierRank = 2,
            Description = "Steady progress",
            FeedbackLevel = "Standard",
            ServiceMonthlyLimits =
            {
                [1] = 10,
                [2] = 5,
                [3] = 3
            }
        },
        new()
        {
            Id = 3,
            Name = "Premium",
            MonthlyPrice = 19.99m,
            IsPopular = false,
            IsPreselected = false,
            TierRank = 3,
            Description = "Unlimited everything",
            FeedbackLevel = "Detailed",
            ServiceMonthlyLimits =
            {
                [1] = -1,
                [2] = -1,
                [3] = -1
            }
        }
    };

    private static Customer SeedCustomer(int tierId = 2) => new()
    {
        Id = TestCustomerId,
        Username = TestUsername,
        Email = "alice@example.com",
        FirstName = "Alice",
        LastName = "Anders",
        TierId = tierId,
        CreatedAt = new DateTime(2026, 1, 15),
        UpdatedAt = DateTime.UtcNow
    };

    private static TestContextNUnit CreateContext(
        List<SubscriptionTier>? tiers = null,
        List<ServiceOrProduct>? services = null,
        Customer? loadedCustomer = null,
        bool profileReturnsNull = false,
        bool tierServiceThrows = false,
        bool updateReturns = true,
        bool updateThrows = false,
        bool includeCustomerIdClaim = true,
        TaskCompletionSource<IReadOnlyList<SubscriptionTier>>? tiersTaskSource = null,
        TaskCompletionSource<bool>? updateTaskSource = null)
    {
        var ctx = new TestContextNUnit();

        var tierMock = new Mock<MySqlSubscriptionTierService>(StubConfig());
        if (tierServiceThrows)
        {
            tierMock.Setup(t => t.GetAllAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Read failure"));
        }
        else if (tiersTaskSource is not null)
        {
            tierMock.Setup(t => t.GetAllAsync(It.IsAny<CancellationToken>()))
                .Returns(tiersTaskSource.Task);
        }
        else
        {
            tierMock.Setup(t => t.GetAllAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(tiers ?? SeedTiers());
        }
        ctx.Services.AddSingleton(tierMock.Object);

        var customerTierMock = new Mock<CustomerTierService>(StubConfig());
        if (updateThrows)
        {
            customerTierMock.Setup(c => c.UpdateTierAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("DB unavailable"));
        }
        else if (updateTaskSource is not null)
        {
            customerTierMock.Setup(c => c.UpdateTierAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .Returns(updateTaskSource.Task);
        }
        else
        {
            customerTierMock.Setup(c => c.UpdateTierAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(updateReturns);
        }
        ctx.Services.AddSingleton(customerTierMock.Object);

        var profileMock = new Mock<CustomerProfileService>(StubConfig());
        profileMock.Setup(p => p.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(profileReturnsNull ? null : loadedCustomer ?? SeedCustomer());
        ctx.Services.AddSingleton(profileMock.Object);

        var serviceRepoMock = new Mock<ServiceOrProductRepository>(StubConfig());
        serviceRepoMock.Setup(s => s.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(services ?? SeedServices());
        ctx.Services.AddSingleton(serviceRepoMock.Object);

        var authContext = ctx.AddAuthorization();
        authContext.SetAuthorized(TestUsername, AuthorizationState.Authorized);
        if (includeCustomerIdClaim)
        {
            authContext.SetClaims(new Claim(ClaimTypes.NameIdentifier, TestCustomerId.ToString()));
        }

        return ctx;
    }

    [Test]
    public void Render_DoesNotThrow()
    {
        using var ctx = CreateContext();
        Assert.DoesNotThrow(() => ctx.Render<Tiers>());
    }

    [Test]
    public void Render_DisplaysAllTiers()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Tiers>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".tier-card"), Has.Count.EqualTo(3));
            Assert.That(cut.Markup, Does.Contain("Free"));
            Assert.That(cut.Markup, Does.Contain("Limited"));
            Assert.That(cut.Markup, Does.Contain("Premium"));
        });
    }

    [Test]
    public async Task Render_WhileTierCatalogLoads_ShowsLoadingPanel()
    {
        var tiersTaskSource = new TaskCompletionSource<IReadOnlyList<SubscriptionTier>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var ctx = CreateContext(tiersTaskSource: tiersTaskSource);
        var cut = ctx.Render<Tiers>();

        Assert.That(cut.Markup, Does.Contain("Loading pricing options"));

        tiersTaskSource.SetResult(SeedTiers());
        await cut.InvokeAsync(() => tiersTaskSource.Task);
    }

    [Test]
    public void Render_WithoutCustomerIdClaim_RedirectsToLogin()
    {
        using var ctx = CreateContext(includeCustomerIdClaim: false);
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();

        ctx.Render<Tiers>();

        Assert.That(navigation.Uri, Does.EndWith("/login?error=sign_in_required"));
    }

    [Test]
    public void Render_ProfileTiersRoute_ShowsDashboardSidebarNavigation()
    {
        using var ctx = CreateContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/profile/tiers");
        var cut = ctx.Render<Tiers>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".dashboard-layout"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll(".sidebar"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll(".sidebar-link"), Has.Count.EqualTo(5));
            Assert.That(cut.Find(".sidebar-link.active").TextContent, Does.Contain("Profile"));
        });
    }

    [Test]
    public void Render_StandaloneTiersRoute_DoesNotShowProfileSidebar()
    {
        using var ctx = CreateContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("/tiers");
        var cut = ctx.Render<Tiers>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".dashboard-layout"), Is.Empty);
            Assert.That(cut.FindAll(".sidebar"), Is.Empty);
            Assert.That(cut.FindAll(".tier-card"), Has.Count.EqualTo(3));
        });
    }

    [Test]
    public void Render_PreselectsCustomerTierAndEnablesSaveButton()
    {
        using var ctx = CreateContext(loadedCustomer: SeedCustomer(tierId: 2));
        var cut = ctx.Render<Tiers>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Selected plan:</strong> Limited"));
            Assert.That(cut.Find(".btn-select").HasAttribute("disabled"), Is.False);
        });
    }

    [Test]
    public void Render_ShowsOnlyAvailableServiceDetailsAndFeedback()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Tiers>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("2 job analysis / month"));
            Assert.That(cut.Markup, Does.Contain("1 company brief / month"));
            Assert.That(cut.Markup, Does.Contain("Voice Interview not included"));
            Assert.That(cut.Markup, Does.Contain("Standard feedback"));
            Assert.That(cut.Markup, Does.Contain("Detailed feedback + tips"));
            Assert.That(cut.Markup, Does.Not.Contain("Hidden Service"));
        });
    }

    [Test]
    public void ClickingTierCard_ChangesSelectedPlan()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Tiers>();

        cut.FindAll(".tier-card")[0].Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Selected plan:</strong> Free"));
            Assert.That(cut.FindAll(".badge-selected"), Is.Not.Empty);
        });
    }

    [Test]
    public void SaveFlow_DoesNotCommitUntilSaveButtonIsClicked()
    {
        using var ctx = CreateContext();
        var customerTierService = ctx.Services.GetRequiredService<CustomerTierService>();
        var customerTierMock = Mock.Get(customerTierService);
        var cut = ctx.Render<Tiers>();

        cut.FindAll(".tier-card")[2].Click();

        customerTierMock.Verify(c => c.UpdateTierAsync(
            It.IsAny<int>(),
            It.IsAny<int>(),
            It.IsAny<CancellationToken>()), Times.Never);

        cut.Find(".btn-select").Click();

        customerTierMock.Verify(c => c.UpdateTierAsync(
            TestCustomerId,
            3,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task SaveSelectedTierAsync_WhileSaving_ShowsSavingStateAndIgnoresSecondSave()
    {
        var updateTaskSource = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var ctx = CreateContext(updateTaskSource: updateTaskSource);
        var customerTierService = ctx.Services.GetRequiredService<CustomerTierService>();
        var customerTierMock = Mock.Get(customerTierService);
        var cut = ctx.Render<Tiers>();
        var saveMethod = typeof(Tiers).GetMethod(
            "SaveSelectedTierAsync",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        cut.FindAll(".tier-card")[0].Click();
        var saveTask = cut.InvokeAsync(() => cut.Find(".btn-select").Click());

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Saving..."));
        });

        await cut.InvokeAsync(() => (Task)saveMethod.Invoke(cut.Instance, null)!);

        customerTierMock.Verify(c => c.UpdateTierAsync(
            It.IsAny<int>(),
            It.IsAny<int>(),
            It.IsAny<CancellationToken>()), Times.Once);

        updateTaskSource.SetResult(true);
        await saveTask;
    }

    [Test]
    public async Task SaveSuccess_ShowsToastThenClosesAndRedirectsToDashboard()
    {
        using var ctx = CreateContext();
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        var cut = ctx.Render<Tiers>();

        cut.FindAll(".tier-card")[2].Click();
        await cut.InvokeAsync(() => cut.Find(".btn-select").Click());

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.FindAll(".status-toast"), Has.Count.EqualTo(1));
            Assert.That(cut.Markup, Does.Contain("Plan updated"));
            Assert.That(cut.Markup, Does.Contain("Your plan was updated to Premium. Taking you to your dashboard..."));
            Assert.That(cut.Markup, Does.Not.Contain("Continue to dashboard"));
        }, timeout: TimeSpan.FromSeconds(1));

        await Task.Delay(TimeSpan.FromSeconds(3));

        Assert.That(navigation.Uri, Does.EndWith("/dashboard"));
    }

    [Test]
    public async Task SaveFailure_WhenServiceReturnsFalse_ShowsCustomerNotFoundErrorAndDoesNotRedirect()
    {
        using var ctx = CreateContext(updateReturns: false);
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        var cut = ctx.Render<Tiers>();

        cut.FindAll(".tier-card")[0].Click();
        await cut.InvokeAsync(() => cut.Find(".btn-select").Click());

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("could not find the customer record"));
            Assert.That(cut.FindAll(".status-toast"), Is.Empty);
            Assert.That(navigation.Uri, Does.Not.EndWith("/dashboard"));
        }, timeout: TimeSpan.FromSeconds(1));
    }

    [Test]
    public async Task SaveFailure_WhenServiceThrows_ShowsGenericErrorAndDoesNotRedirect()
    {
        using var ctx = CreateContext(updateThrows: true);
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        var cut = ctx.Render<Tiers>();

        cut.FindAll(".tier-card")[0].Click();
        await cut.InvokeAsync(() => cut.Find(".btn-select").Click());

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("could not update your plan"));
            Assert.That(cut.FindAll(".status-toast"), Is.Empty);
            Assert.That(navigation.Uri, Does.Not.EndWith("/dashboard"));
        }, timeout: TimeSpan.FromSeconds(1));
    }

    [Test]
    public async Task SaveSelectedTierAsync_WithoutSelection_ShowsChooseTierError()
    {
        using var ctx = CreateContext(profileReturnsNull: true);
        var cut = ctx.Render<Tiers>();
        var saveMethod = typeof(Tiers).GetMethod(
            "SaveSelectedTierAsync",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var stateHasChangedMethod = typeof(ComponentBase).GetMethod(
            "StateHasChanged",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        await cut.InvokeAsync(async () =>
        {
            await (Task)saveMethod.Invoke(cut.Instance, null)!;
            stateHasChangedMethod.Invoke(cut.Instance, null);
        });

        Assert.That(cut.Markup, Does.Contain("Please choose a tier before saving it."));
    }

    [Test]
    public async Task SaveSelectedTierAsync_WithoutCustomerId_ShowsAccountError()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Tiers>();
        var customerIdField = typeof(Tiers).GetField(
            "_customerId",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var saveMethod = typeof(Tiers).GetMethod(
            "SaveSelectedTierAsync",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var stateHasChangedMethod = typeof(ComponentBase).GetMethod(
            "StateHasChanged",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        cut.FindAll(".tier-card")[0].Click();
        await cut.InvokeAsync(() => customerIdField.SetValue(cut.Instance, null));
        await cut.InvokeAsync(async () =>
        {
            await (Task)saveMethod.Invoke(cut.Instance, null)!;
            stateHasChangedMethod.Invoke(cut.Instance, null);
        });

        Assert.That(cut.Markup, Does.Contain("We could not identify your account. Please sign in again."));
    }

    [Test]
    public void SelectTier_WhileSaving_DoesNotChangeSelection()
    {
        using var ctx = CreateContext(profileReturnsNull: true);
        var cut = ctx.Render<Tiers>();
        var isSavingField = typeof(Tiers).GetField(
            "_isSaving",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var selectedTierIdField = typeof(Tiers).GetField(
            "_selectedTierId",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var selectTierMethod = typeof(Tiers).GetMethod(
            "SelectTier",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        isSavingField.SetValue(cut.Instance, true);
        selectTierMethod.Invoke(cut.Instance, [SeedTiers()[1]]);

        Assert.That(selectedTierIdField.GetValue(cut.Instance), Is.Null);
    }

    [Test]
    public async Task SelectingAnotherTier_ClearsToastAndCancelsPendingRedirect()
    {
        using var ctx = CreateContext();
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        var cut = ctx.Render<Tiers>();

        cut.FindAll(".tier-card")[0].Click();
        await cut.InvokeAsync(() => cut.Find(".btn-select").Click());

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.FindAll(".status-toast"), Has.Count.EqualTo(1));
        }, timeout: TimeSpan.FromSeconds(1));

        cut.FindAll(".tier-card")[2].Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.FindAll(".status-toast"), Is.Empty);
            Assert.That(cut.Markup, Does.Contain("Selected plan:</strong> Premium"));
        }, timeout: TimeSpan.FromSeconds(1));

        await Task.Delay(TimeSpan.FromSeconds(3));

        Assert.That(navigation.Uri, Does.Not.EndWith("/dashboard"));
    }

    [Test]
    public async Task BeginSuccessRedirectAsync_WhenDisposed_SkipsNavigation()
    {
        using var ctx = CreateContext();
        var navigation = ctx.Services.GetRequiredService<NavigationManager>();
        var cut = ctx.Render<Tiers>();
        var disposedField = typeof(Tiers).GetField(
            "_disposed",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var beginRedirectMethod = typeof(Tiers).GetMethod(
            "BeginSuccessRedirectAsync",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        await cut.InvokeAsync(() => disposedField.SetValue(cut.Instance, true));
        await cut.InvokeAsync(() => (Task)beginRedirectMethod.Invoke(cut.Instance, null)!);

        await Task.Delay(TimeSpan.FromSeconds(3));

        Assert.That(navigation.Uri, Does.Not.EndWith("/dashboard"));
    }

    [Test]
    public void Render_ShowsErrorPanel_WhenTierServiceThrows()
    {
        using var ctx = CreateContext(tierServiceThrows: true);
        var cut = ctx.Render<Tiers>();

        Assert.That(cut.Markup, Does.Contain("could not load the tier options"));
    }

    [Test]
    public void Render_FormatsPrice_WithDollarSign()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Tiers>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("$0.00"));
            Assert.That(cut.Markup, Does.Contain("$9.99"));
            Assert.That(cut.Markup, Does.Contain("$19.99"));
        });
    }

    [Test]
    public void Render_WithNoProfileSelection_ShowsChoosePlanHint()
    {
        using var ctx = CreateContext(profileReturnsNull: true);
        var cut = ctx.Render<Tiers>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Choose one plan above, then click Select plan to save it."));
            Assert.That(cut.Find(".btn-select").HasAttribute("disabled"), Is.True);
        });
    }

    [TestCase(null, "Feedback")]
    [TestCase("Advanced", "Advanced feedback")]
    [TestCase("Basic", "Basic feedback")]
    public void FormatFeedbackLevel_ReturnsExpectedText(string? feedbackLevel, string expected)
    {
        var method = typeof(Tiers).GetMethod(
            "FormatFeedbackLevel",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;

        var result = (string)method.Invoke(null, [feedbackLevel])!;

        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase(-1, "job analysis", "job analyses", "Unlimited job analyses")]
    [TestCase(0, "job analysis", "job analyses", "No job analyses")]
    [TestCase(1, "job analysis", "job analyses", "1 job analysis / month")]
    [TestCase(4, "job analysis", "job analyses", "4 job analyses / month")]
    public void FormatUsageLimit_ReturnsExpectedText(int limit, string singularLabel, string pluralLabel, string expected)
    {
        var method = typeof(Tiers).GetMethod(
            "FormatUsageLimit",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;

        var result = (string)method.Invoke(null, [limit, singularLabel, pluralLabel])!;

        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase(null, "?")]
    [TestCase("alice", "A")]
    public void UsernameInitial_ReturnsExpectedValue(string? username, string expected)
    {
        var method = typeof(Tiers).GetMethod(
            "UsernameInitial",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;

        var result = (string)method.Invoke(null, [username])!;

        Assert.That(result, Is.EqualTo(expected));
    }
}
