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
public class EditProfileTests
{
    private const int TestCustomerId = 42;
    private const string TestUsername = "alice";

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static Customer SeedCustomer() => new()
    {
        Id = TestCustomerId,
        Username = TestUsername,
        Email = "alice@example.com",
        FirstName = "Alice",
        LastName = "Anders",
        TierId = 2,
        CreatedAt = new DateTime(2026, 1, 15),
        UpdatedAt = DateTime.UtcNow
    };

    private static TestContextNUnit CreateContext(
        Customer? loadedCustomer = null,
        bool updateReturns = true,
        bool deleteReturns = true,
        Exception? updateThrows = null,
        Exception? deleteThrows = null,
        bool authorize = true,
        string? customerIdClaim = null,
        bool tierMissing = false,
        Action<Mock<CustomerProfileService>>? customizeProfileMock = null)
    {
        var ctx = new TestContextNUnit();

        var profileMock = new Mock<CustomerProfileService>(StubConfig());
        profileMock.Setup(p => p.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(loadedCustomer ?? SeedCustomer());

        if (updateThrows is not null)
        {
            profileMock.Setup(p => p.UpdateProfileAsync(
                    It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(updateThrows);
        }
        else
        {
            profileMock.Setup(p => p.UpdateProfileAsync(
                    It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(updateReturns);
        }

        if (deleteThrows is not null)
        {
            profileMock.Setup(p => p.DeleteAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(deleteThrows);
        }
        else
        {
            profileMock.Setup(p => p.DeleteAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(deleteReturns);
        }

        customizeProfileMock?.Invoke(profileMock);
        ctx.Services.AddSingleton(profileMock.Object);

        var tierMock = new Mock<MySqlSubscriptionTierService>(StubConfig());
        tierMock.Setup(t => t.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
            {
                if (tierMissing)
                {
                    return null;
                }

                return id switch
                {
                    1 => new SubscriptionTier { Id = 1, Name = "Free" },
                    2 => new SubscriptionTier { Id = 2, Name = "Limited" },
                    3 => new SubscriptionTier { Id = 3, Name = "Premium" },
                    _ => null
                };
            });
        ctx.Services.AddSingleton(tierMock.Object);

        var auth = ctx.AddAuthorization();
        if (authorize)
        {
            auth.SetAuthorized(TestUsername, AuthorizationState.Authorized);
            auth.SetClaims(new Claim(ClaimTypes.NameIdentifier, customerIdClaim ?? TestCustomerId.ToString()));
        }
        else
        {
            auth.SetAuthorized(string.Empty, AuthorizationState.Unauthorized);
        }

        return ctx;
    }

    [Test]
    public void Render_PopulatesFormWithCurrentCustomerData()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<EditProfile>();

        cut.WaitForAssertion(() =>
        {
            // Username chip shows the loaded username
            Assert.That(cut.Markup, Does.Contain(TestUsername));
            // Form inputs are populated via @bind
            Assert.That(cut.Find("input[type='email']").GetAttribute("value"), Is.EqualTo("alice@example.com"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void Render_ShowsTierName()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<EditProfile>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Limited"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void Render_WhenTierLookupMissing_FallsBackToFree()
    {
        using var ctx = CreateContext(tierMissing: true);
        var cut = ctx.Render<EditProfile>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Free"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void SaveProfile_WithValidInputs_ShowsSuccessMessage()
    {
        using var ctx = CreateContext(updateReturns: true);
        var cut = ctx.Render<EditProfile>();

        cut.WaitForState(() => cut.FindAll(".btn-save").Any(), TimeSpan.FromSeconds(2));
        cut.Find(".btn-save").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.FindAll(".alert-success"), Is.Not.Empty);
            Assert.That(cut.Markup, Does.Contain("Profile updated successfully"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void SaveProfile_WithEmptyFirstName_ShowsValidationError()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<EditProfile>();

        cut.WaitForState(() => cut.FindAll("input").Any(), TimeSpan.FromSeconds(2));
        // The first .form-input is First Name
        var inputs = cut.FindAll(".form-input").ToList();
        inputs[0].Change(string.Empty);
        cut.Find(".btn-save").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("First name is required"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void SaveProfile_WithEmptyLastName_ShowsValidationError()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<EditProfile>();

        cut.WaitForState(() => cut.FindAll("input").Any(), TimeSpan.FromSeconds(2));
        var inputs = cut.FindAll(".form-input").ToList();
        inputs[1].Change(string.Empty); // last name
        cut.Find(".btn-save").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Last name is required"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void SaveProfile_WithInvalidEmail_ShowsValidationError()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<EditProfile>();

        cut.WaitForState(() => cut.FindAll("input[type='email']").Any(), TimeSpan.FromSeconds(2));
        cut.Find("input[type='email']").Change("not-an-email"); // missing '@'
        cut.Find(".btn-save").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("valid email address"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void SaveProfile_WhenServiceReturnsFalse_ShowsCannotUpdateError()
    {
        using var ctx = CreateContext(updateReturns: false);
        var cut = ctx.Render<EditProfile>();

        cut.WaitForState(() => cut.FindAll(".btn-save").Any(), TimeSpan.FromSeconds(2));
        cut.Find(".btn-save").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Could not update your profile"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void SaveProfile_WhenServiceThrows_ShowsGenericError()
    {
        using var ctx = CreateContext(updateThrows: new InvalidOperationException("DB down"));
        var cut = ctx.Render<EditProfile>();

        cut.WaitForState(() => cut.FindAll(".btn-save").Any(), TimeSpan.FromSeconds(2));
        cut.Find(".btn-save").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("error occurred while saving"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void DeleteAccount_ShowsConfirmationPanel_BeforeDestructiveCall()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<EditProfile>();

        cut.WaitForState(() => cut.FindAll(".btn-delete").Any(), TimeSpan.FromSeconds(2));
        cut.Find(".btn-delete").Click();

        Assert.That(cut.FindAll(".delete-confirm"), Is.Not.Empty);
        Assert.That(cut.Markup, Does.Contain("Are you sure?"));
    }

    [Test]
    public void DeleteAccount_HideConfirmation_CancelsDeletion()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<EditProfile>();

        cut.WaitForState(() => cut.FindAll(".btn-delete").Any(), TimeSpan.FromSeconds(2));
        cut.Find(".btn-delete").Click();

        // Click the Cancel button inside the delete confirmation panel
        cut.Find(".delete-confirm .btn-cancel").Click();

        Assert.That(cut.FindAll(".delete-confirm"), Is.Empty);
    }

    [Test]
    public void DeleteAccount_Confirmed_PostsToAccountDelete()
    {
        using var ctx = CreateContext(deleteReturns: true);
        var cut = ctx.Render<EditProfile>();

        cut.WaitForState(() => cut.FindAll(".btn-delete").Any(), TimeSpan.FromSeconds(2));
        cut.Find(".btn-delete").Click();

        var form = cut.Find(".delete-confirm form");
        Assert.Multiple(() =>
        {
            Assert.That(form.GetAttribute("method"), Is.EqualTo("post"));
            Assert.That(form.GetAttribute("action"), Is.EqualTo("/account/delete"));
            Assert.That(form.GetAttribute("data-enhance"), Is.EqualTo("false"));
            Assert.That(cut.Find(".btn-delete-confirm").GetAttribute("type"), Is.EqualTo("submit"));
        });
    }

    [Test]
    public void Render_WithDeleteFailedQuery_ShowsError()
    {
        using var ctx = CreateContext();
        var nav = (NavigationManager)ctx.Services.GetService(typeof(NavigationManager))!;
        nav.NavigateTo("/profile/edit?error=delete_failed");

        var cut = ctx.Render<EditProfile>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Could not delete your account"));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void Render_WhenCustomerIdClaimIsInvalid_ShowsIdentifyAccountError()
    {
        using var ctx = CreateContext(customerIdClaim: "abc");
        var cut = ctx.Render<EditProfile>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Could not identify your account."));
            Assert.That(cut.Markup, Does.Not.Contain("Loading profile..."));
        }, timeout: TimeSpan.FromSeconds(2));
    }

    [Test]
    public void Render_WhenCustomerNotFound_ShowsErrorState()
    {
        using var ctx = CreateContext(customizeProfileMock: m =>
        {
            m.Setup(p => p.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((Customer?)null);
        });
        var cut = ctx.Render<EditProfile>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Customer profile not found"));
        }, timeout: TimeSpan.FromSeconds(2));
    }
}
