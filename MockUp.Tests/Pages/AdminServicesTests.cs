using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MockUp.Components.Pages;
using MockUp.Models;
using MockUp.Services;
using Moq;
using System.Reflection;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]
public class AdminServicesTests
{
    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    /// <summary>
    /// Verifies that admin services page loads and displys services along with tier limits 
    /// and availabilty status correctly 
    /// </summary>
    [Test]
    public void Render_LoadsServicesAndTierLimits()
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out _,
            out _,
            out _);

        var cut = ctx.Render<AdminServices>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Job Listing Analysis"));
            Assert.That(cut.Markup, Does.Contain("Voice Mock Interview"));
            Assert.That(cut.Markup, Does.Contain("Free: 2 | Limited: 10 | Premium: Unlimited"));
            Assert.That(cut.Markup, Does.Contain("Inactive"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    /// <summary>
    /// Verifies that when no services are avilable the UI displays an empty state message 
    /// </summary>
    [Test]
    public void Render_WhenNoServices_ShowsEmptyState()
    {
        using var ctx = CreateContext(
            [],
            Tiers(),
            out _,
            out _,
            out _);

        var cut = ctx.Render<AdminServices>();

        cut.WaitForAssertion(() =>
            Assert.That(cut.Markup, Does.Contain("No services found. Run the migration script to seed data.")),
            timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void Edit_WhenUnavailableServiceIsOpen_ShowsInactiveBadge()
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out _,
            out _,
            out _);

        var cut = ctx.Render<AdminServices>();

        cut.WaitForAssertion(() =>
        {
            cut.Find("#edit-service-2").Click();
            var inactiveBadge = cut.Find(".badge-inactive");
            Assert.That(inactiveBadge.TextContent, Is.EqualTo("Inactive"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    /// <summary>
    /// Verifies that if service  loading fails and error message is displayed along with fallback UI 
    /// </summary>
    [Test]
    public void Render_WhenLoadFails_ShowsErrorAndEmptyState()
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out var serviceRepo,
            out _,
            out _);
        serviceRepo.Setup(repo => repo.GetAllAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("load failed"));

        var cut = ctx.Render<AdminServices>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("The service catalog could not be loaded right now."));
            Assert.That(cut.Markup, Does.Contain("No services found"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    /// <summary>
    /// Verifies that cancelling edit mode restores the original read-only state of a service row.
    /// </summary>
    [Test]
    public void Edit_WhenCancelled_ReturnsToReadOnlyRow()
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out _,
            out _,
            out _);
        var cut = ctx.Render<AdminServices>();

        cut.Find("#edit-service-1").Click();
        cut.Find("#service-name-1").Change("Changed name");
        cut.Find("#cancel-service-1").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("#service-name-1"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("Changed name"));
            Assert.That(cut.Markup, Does.Contain("Job Listing Analysis"));
        });
    }

    /// <summary>
    /// Verifies validation logic when invalid inputs are provided during service editing.
    /// Ensures no update call is made when validation fails.
    /// </summary>
    [TestCase("", "Description", "Practice", "9.99", "2", "10", "-1", "Service name is required.")]
    [TestCase("Name", "", "Practice", "9.99", "2", "10", "-1", "Service description is required.")]
    [TestCase("Name", "Description", "", "9.99", "2", "10", "-1", "Service category is required.")]
    [TestCase("Name", "Description", "Practice", "-0.01", "2", "10", "-1", "Value/cost must be zero or greater.")]
    [TestCase("Name", "Description", "Practice", "9.99", "two", "10", "-1", "Tier quantities must be whole numbers.")]
    [TestCase("Name", "Description", "Practice", "9.99", "-2", "10", "-1", "Tier quantities must be -1 or greater.")]
    [TestCase("Name", "Description", "Practice", "9.99", "0", "0", "0", "At least one tier quantity must be greater than zero or unlimited.")]
    public void ApplyEdit_WithInvalidDraft_ShowsValidationError(
        string name,
        string description,
        string category,
        string value,
        string freeLimit,
        string limitedLimit,
        string premiumLimit,
        string expectedError)
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out _,
            out _,
            out var adminService);
        var cut = ctx.Render<AdminServices>();

        BeginEditAndFillDraft(cut, name, description, category, value, freeLimit, limitedLimit, premiumLimit);
        cut.Find("#apply-service-1").Click();

        Assert.That(cut.Markup, Does.Contain(expectedError));
        adminService.Verify(service => service.UpdateAsync(It.IsAny<AdminServiceUpdateRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Verifies that tier preview dynamically updates based on input changes.
    /// </summary>
    [Test]
    public void EditDraft_ShowsRequiredTierPreviewFallbacks()
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out _,
            out _,
            out _);
        var cut = ctx.Render<AdminServices>();

        cut.Find("#edit-service-1").Click();
        Assert.That(cut.Markup, Does.Contain("Required tier preview"));
        Assert.That(cut.Markup, Does.Contain("Free"));

        cut.Find("#service-free-limit-1").Change("0");
        cut.Find("#service-limited-limit-1").Change("5");
        Assert.That(cut.Markup, Does.Contain("Limited"));

        cut.Find("#service-limited-limit-1").Change("0");
        cut.Find("#service-premium-limit-1").Change("-1");
        Assert.That(cut.Markup, Does.Contain("Premium"));

        cut.Find("#service-premium-limit-1").Change("bad");
        Assert.That(cut.Markup, Does.Contain("Invalid"));
    }

    /// <summary>
    /// Verifies successful update flow: saves changes, reloads data, and displays success message.
    /// </summary>
    [Test]
    public void ApplyEdit_WhenSaveSucceeds_ReloadsAndShowsSuccess()
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out var serviceRepo,
            out _,
            out var adminService);
        adminService.Setup(service => service.UpdateAsync(It.IsAny<AdminServiceUpdateRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        serviceRepo.SetupSequence(repo => repo.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Services())
            .ReturnsAsync([UpdatedService()]);
        var cut = ctx.Render<AdminServices>();

        BeginEditAndFillDraft(cut, " Updated Name ", " Updated description ", " Practice ", "12.75", "0", "5", "-1");
        cut.Find("#apply-service-1").Click();

        cut.WaitForAssertion(() =>
            Assert.That(cut.Markup, Does.Contain("Updated \"Updated Name\" successfully.")),
            timeout: TimeSpan.FromSeconds(2));

        adminService.Verify(service => service.UpdateAsync(
            It.Is<AdminServiceUpdateRequest>(request =>
                request.ServiceId == 1 &&
                request.Name == "Updated Name" &&
                request.Description == "Updated description" &&
                request.Category == "Practice" &&
                request.Value == 12.75m &&
                request.FreeLimit == 0 &&
                request.LimitedLimit == 5 &&
                request.PremiumLimit == -1),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>
    /// Verifies behavior when service update fails because the service no longer exists.
    /// </summary>
    [Test]
    public void ApplyEdit_WhenServiceNoLongerExists_ShowsFailure()
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out _,
            out _,
            out var adminService);
        adminService.Setup(service => service.UpdateAsync(It.IsAny<AdminServiceUpdateRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var cut = ctx.Render<AdminServices>();

        BeginEditAndFillDraft(cut, "Updated Name", "Updated description", "Practice", "12.75", "0", "5", "-1");
        cut.Find("#apply-service-1").Click();

        cut.WaitForAssertion(() =>
            Assert.That(cut.Markup, Does.Contain("Could not save changes for \"Updated Name\" because the service no longer exists.")),
            timeout: TimeSpan.FromSeconds(2));
    }

    
    [Test]
    public void ApplyEdit_WhenSaveThrows_ShowsError()
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out _,
            out _,
            out var adminService);
        adminService.Setup(service => service.UpdateAsync(It.IsAny<AdminServiceUpdateRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("save failed"));
        var cut = ctx.Render<AdminServices>();

        BeginEditAndFillDraft(cut, "Updated Name", "Updated description", "Practice", "12.75", "0", "5", "-1");
        cut.Find("#apply-service-1").Click();

        cut.WaitForAssertion(() =>
            Assert.That(cut.Markup, Does.Contain("An error occurred while saving \"Updated Name\". No changes were saved.")),
            timeout: TimeSpan.FromSeconds(2));
    }

    /// <summary>
    /// Verifies modal behavior when cancelling a status change action.
    /// </summary>
    [Test]
    public void StatusChange_WhenCancelled_ClosesModal()
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out _,
            out _,
            out _);
        var cut = ctx.Render<AdminServices>();

        cut.Find("#deactivate-service-1").Click();
        Assert.That(cut.Markup, Does.Contain("Deactivate \"Job Listing Analysis\"?"));

        cut.Find(".modal-card .btn-cancel").Click();

        Assert.That(cut.FindAll(".modal-card"), Is.Empty);
    }

    [Test]
    public void StatusChange_WhenDeactivateSucceeds_ReloadsAndClosesModal()
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out var serviceRepo,
            out _,
            out _);
        serviceRepo.Setup(repo => repo.SetAvailableAsync(1, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        serviceRepo.SetupSequence(repo => repo.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Services())
            .ReturnsAsync([UpdatedService(isAvailable: false)]);
        var cut = ctx.Render<AdminServices>();

        cut.Find("#deactivate-service-1").Click();
        cut.Find(".btn-confirm-deactivate").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.FindAll(".modal-card"), Is.Empty);
            Assert.That(cut.Markup, Does.Contain("Inactive"));
        }, timeout: TimeSpan.FromSeconds(2));
        serviceRepo.Verify(repo => repo.SetAvailableAsync(1, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public void StatusChange_WhenActivateFails_ShowsFailure()
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out var serviceRepo,
            out _,
            out _);
        serviceRepo.Setup(repo => repo.SetAvailableAsync(2, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var cut = ctx.Render<AdminServices>();

        cut.Find("#activate-service-2").Click();
        Assert.That(cut.Markup, Does.Contain("Activate \"Voice Mock Interview\"?"));
        Assert.That(cut.Markup, Does.Contain("This will make the service available to customers immediately"));
        cut.Find(".btn-confirm-deactivate").Click();

        cut.WaitForAssertion(() =>
            Assert.That(cut.Markup, Does.Contain("Could not activate \"Voice Mock Interview\". The service may no longer exist.")),
            timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void StatusChange_WhenDeactivateThrows_ShowsError()
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out var serviceRepo,
            out _,
            out _);
        serviceRepo.Setup(repo => repo.SetAvailableAsync(1, false, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("status failed"));
        var cut = ctx.Render<AdminServices>();

        cut.Find("#deactivate-service-1").Click();
        cut.Find(".btn-confirm-deactivate").Click();

        cut.WaitForAssertion(() =>
            Assert.That(cut.Markup, Does.Contain("An error occurred while deactivating \"Job Listing Analysis\". The service remains active.")),
            timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void Render_WhileLoading_ShowsLoadingRow()
    {
        var servicesTask = new TaskCompletionSource<IReadOnlyList<ServiceOrProduct>>();
        var ctx = new TestContextNUnit();
        var config = StubConfig();

        var serviceRepo = new Mock<ServiceOrProductRepository>(config);
        serviceRepo.Setup(repo => repo.GetAllAsync(It.IsAny<CancellationToken>())).Returns(servicesTask.Task);
        ctx.Services.AddSingleton(serviceRepo.Object);

        var tierService = new Mock<MySqlSubscriptionTierService>(config);
        tierService.Setup(service => service.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Tiers());
        ctx.Services.AddSingleton(tierService.Object);

        var adminService = new Mock<MySqlServiceCatalogAdminService>(config);
        ctx.Services.AddSingleton(adminService.Object);

        var auth = ctx.AddAuthorization();
        auth.SetAuthorized("admin", AuthorizationState.Authorized);
        auth.SetRoles("Admin");

        using (ctx)
        {
            var cut = ctx.Render<AdminServices>();

            Assert.That(cut.Markup, Does.Contain("Loading services"));
            servicesTask.SetResult(Services());
        }
    }

    [Test]
    public async Task HelperMethods_CoverGuardBranchesAndFallbacks()
    {
        using var ctx = CreateContext(
            Services(),
            Tiers(),
            out _,
            out _,
            out _);
        var cut = ctx.Render<AdminServices>();

        Assert.That(cut.Markup, Does.Contain("Inactive"));

        var componentType = typeof(AdminServices);
        var draftType = componentType.GetNestedType("ServiceEditorDraft", BindingFlags.NonPublic)!;
        var limitsType = componentType.GetNestedType("ServiceTierLimits", BindingFlags.NonPublic)!;

        var emptyLimits = Activator.CreateInstance(limitsType, 0, 0, 0)!;
        Assert.That(limitsType.GetProperty("RequiredTierId")!.GetValue(emptyLimits), Is.EqualTo(0));

        SetPrivateField(cut.Instance, "_isSaving", true);
        InvokePrivateInstance(cut.Instance, "BeginEdit", Services()[0]);
        Assert.That(GetPrivateField<object?>(cut.Instance, "_editDraft"), Is.Null);

        var draft = Activator.CreateInstance(draftType)!;
        draftType.GetProperty("ServiceId")!.SetValue(draft, 1);
        SetPrivateField(cut.Instance, "_editDraft", draft);
        InvokePrivateInstance(cut.Instance, "CancelEdit");
        Assert.That(GetPrivateField<object?>(cut.Instance, "_editDraft"), Is.SameAs(draft));

        SetPrivateField(cut.Instance, "_confirmingService", null);
        InvokePrivateInstance(cut.Instance, "AskStatusChange", Services()[0], false);
        Assert.That(GetPrivateField<ServiceOrProduct?>(cut.Instance, "_confirmingService"), Is.Null);

        await InvokePrivateInstanceAsync(cut.Instance, "ConfirmStatusChangeAsync");

        await InvokePrivateInstanceAsync(cut.Instance, "ApplyEditAsync");

        SetPrivateField(cut.Instance, "_editDraft", null);
        SetPrivateField(cut.Instance, "_tierNamesById", new Dictionary<int, string>());

        Assert.Multiple(() =>
        {
            Assert.That(InvokePrivateInstance<string>(cut.Instance, "GetDraftRequiredTierLabel"), Is.EqualTo("Not set"));
            Assert.That(InvokePrivateInstance<string>(cut.Instance, "GetTierName", 1), Is.EqualTo("Free"));
            Assert.That(InvokePrivateInstance<string>(cut.Instance, "GetTierName", 2), Is.EqualTo("Limited"));
            Assert.That(InvokePrivateInstance<string>(cut.Instance, "GetTierName", 3), Is.EqualTo("Premium"));
            Assert.That(InvokePrivateInstance<string>(cut.Instance, "GetTierName", 99), Is.EqualTo("Unknown"));
            Assert.That(InvokePrivateStatic<string>(typeof(AdminServices), "GetStatusSavingText", true), Does.Contain("Activating"));
        });
    }

    private static TestContextNUnit CreateContext(
        IReadOnlyList<ServiceOrProduct> services,
        IReadOnlyList<SubscriptionTier> tiers,
        out Mock<ServiceOrProductRepository> serviceRepo,
        out Mock<MySqlSubscriptionTierService> tierService,
        out Mock<MySqlServiceCatalogAdminService> adminService)
    {
        var ctx = new TestContextNUnit();
        var config = StubConfig();

        serviceRepo = new Mock<ServiceOrProductRepository>(config);
        serviceRepo.Setup(repo => repo.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(services);
        serviceRepo.Setup(repo => repo.SetAvailableAsync(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        ctx.Services.AddSingleton(serviceRepo.Object);

        tierService = new Mock<MySqlSubscriptionTierService>(config);
        tierService.Setup(service => service.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(tiers);
        ctx.Services.AddSingleton(tierService.Object);

        adminService = new Mock<MySqlServiceCatalogAdminService>(config);
        adminService.Setup(service => service.UpdateAsync(It.IsAny<AdminServiceUpdateRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        ctx.Services.AddSingleton(adminService.Object);

        var auth = ctx.AddAuthorization();
        auth.SetAuthorized("admin", AuthorizationState.Authorized);
        auth.SetRoles("Admin");

        return ctx;
    }

    private static void BeginEditAndFillDraft(
        IRenderedComponent<AdminServices> cut,
        string name,
        string description,
        string category,
        string value,
        string freeLimit,
        string limitedLimit,
        string premiumLimit)
    {
        cut.Find("#edit-service-1").Click();
        cut.Find("#service-name-1").Change(name);
        cut.Find("#service-description-1").Change(description);
        cut.Find("#service-category-1").Change(category);
        cut.Find("#service-value-1").Change(value);
        cut.Find("#service-free-limit-1").Change(freeLimit);
        cut.Find("#service-limited-limit-1").Change(limitedLimit);
        cut.Find("#service-premium-limit-1").Change(premiumLimit);
    }

    private static T GetPrivateField<T>(object target, string fieldName)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        return (T)field!.GetValue(target)!;
    }

    private static void SetPrivateField(object target, string fieldName, object? value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        field!.SetValue(target, value);
    }

    private static object? InvokePrivateInstance(object target, string methodName, params object[] arguments)
    {
        var method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        return method!.Invoke(target, arguments);
    }

    private static T InvokePrivateInstance<T>(object target, string methodName, params object[] arguments)
    {
        return (T)InvokePrivateInstance(target, methodName, arguments)!;
    }

    private static async Task InvokePrivateInstanceAsync(object target, string methodName, params object[] arguments)
    {
        var task = (Task)InvokePrivateInstance(target, methodName, arguments)!;
        await task;
    }

    private static T InvokePrivateStatic<T>(Type targetType, string methodName, params object[] arguments)
    {
        var method = targetType.GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static);
        return (T)method!.Invoke(null, arguments)!;
    }

    private static IReadOnlyList<ServiceOrProduct> Services() =>
    [
        new()
        {
            Id = 1,
            Name = "Job Listing Analysis",
            Description = "Analyze a posting",
            Category = "Practice",
            Value = 9.99m,
            IsAvailable = true
        },
        new()
        {
            Id = 2,
            Name = "Voice Mock Interview",
            Description = "Practice out loud",
            Category = "Interview",
            Value = 19.99m,
            IsAvailable = false
        }
    ];

    private static ServiceOrProduct UpdatedService(bool isAvailable = true) => new()
    {
        Id = 1,
        Name = "Updated Name",
        Description = "Updated description",
        Category = "Practice",
        Value = 12.75m,
        IsAvailable = isAvailable
    };

    private static IReadOnlyList<SubscriptionTier> Tiers() =>
    [
        new()
        {
            Id = 1,
            Name = "Free",
            ServiceMonthlyLimits = new Dictionary<int, int> { [1] = 2, [2] = 0 }
        },
        new()
        {
            Id = 2,
            Name = "Limited",
            ServiceMonthlyLimits = new Dictionary<int, int> { [1] = 10, [2] = 3 }
        },
        new()
        {
            Id = 3,
            Name = "Premium",
            ServiceMonthlyLimits = new Dictionary<int, int> { [1] = -1, [2] = -1 }
        }
    ];
}
