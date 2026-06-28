using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MockUp.Components.Pages;
using MockUp.Services;
using Moq;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]
public class SignupTests
{
    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static TestContextNUnit CreateContext()
    {
        var ctx = new TestContextNUnit();
        var signupMock = new Mock<CustomerSignupService>(StubConfig());
        ctx.Services.AddSingleton(signupMock.Object);
        return ctx;
    }

    private static IRenderedComponent<Signup> RenderAfterNavigate(TestContextNUnit ctx, string queryString)
    {
        var nav = (NavigationManager)ctx.Services.GetService(typeof(NavigationManager))!;
        nav.NavigateTo("/signup" + queryString);
        return ctx.Render<Signup>();
    }

    [Test]
    public void Render_DoesNotThrow()
    {
        using var ctx = CreateContext();
        Assert.DoesNotThrow(() => ctx.Render<Signup>());
    }

    [Test]
    public void Render_FormPostsToAuthSignupEndpoint()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        var form = cut.Find("form");
        Assert.Multiple(() =>
        {
            Assert.That(form.GetAttribute("method"), Is.EqualTo("post"));
            Assert.That(form.GetAttribute("action"), Is.EqualTo("/auth/signup"));
        });
    }

    [Test]
    public void Render_ShowsAllRequiredFields()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("#username").HasAttribute("required"), Is.True);
            Assert.That(cut.Find("#email").HasAttribute("required"), Is.True);
            Assert.That(cut.Find("#firstName").HasAttribute("required"), Is.True);
            Assert.That(cut.Find("#lastName").HasAttribute("required"), Is.True);
            Assert.That(cut.Find("#password").HasAttribute("required"), Is.True);
        });
    }

    [Test]
    public void Render_PasswordEnforces8CharacterMinimum()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        var password = cut.Find("#password");
        Assert.That(password.GetAttribute("minlength"), Is.EqualTo("8"));
    }

    [Test]
    public void Render_EmailFieldUsesEmailType()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        var email = cut.Find("#email");
        Assert.That(email.GetAttribute("type"), Is.EqualTo("email"));
    }

    [Test]
    public void Render_ShowsLinkBackToLogin()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        Assert.That(cut.Markup, Does.Contain("href=\"/login\""));
    }

    [Test]
    public void Render_ShowsGoogleSignupButton()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        var googleButton = cut.Find("a.btn-google");
        Assert.Multiple(() =>
        {
            Assert.That(googleButton.GetAttribute("href"), Is.EqualTo("/auth/google?source=signup"));
            Assert.That(googleButton.TextContent, Does.Contain("Sign up with Google"));
        });
    }

    [Test]
    public void Render_ShowsLinkedInSignupButton()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        var linkedInButton = cut.Find("a.btn-linkedin");
        Assert.Multiple(() =>
        {
            Assert.That(linkedInButton.GetAttribute("href"), Is.EqualTo("/auth/linkedin?source=signup"));
            Assert.That(linkedInButton.TextContent, Does.Contain("Sign up with LinkedIn"));
            Assert.That(linkedInButton.QuerySelector(".linkedin-logo"), Is.Not.Null);
            Assert.That(linkedInButton.QuerySelector(".linkedin-badge"), Is.Not.Null);
        });
    }

    [Test]
    public void Render_WithDuplicateUsernameError_ShowsCorrectMessage()
    {
        using var ctx = CreateContext();
        var cut = RenderAfterNavigate(ctx, "?error=duplicate_username");

        Assert.That(cut.Markup, Does.Contain("Username already exists"));
    }

    [Test]
    public void Render_WithInvalidInputError_ShowsCorrectMessage()
    {
        using var ctx = CreateContext();
        var cut = RenderAfterNavigate(ctx, "?error=invalid_input");

        Assert.That(cut.Markup, Does.Contain("Please complete all required fields"));
    }

    [Test]
    public void Render_WithDuplicateEmailError_ShowsCorrectMessage()
    {
        using var ctx = CreateContext();
        var cut = RenderAfterNavigate(ctx, "?error=duplicate_email");

        Assert.That(cut.Markup, Does.Contain("An account already exists with this email"));
    }

    [Test]
    public void Render_WithSignupFailedError_ShowsCorrectMessage()
    {
        using var ctx = CreateContext();
        var cut = RenderAfterNavigate(ctx, "?error=signup_failed");

        Assert.That(cut.Markup, Does.Contain("Signup failed. Please try again"));
    }

    [Test]
    public void Render_WithGoogleAuthCancelledError_ShowsCorrectMessage()
    {
        using var ctx = CreateContext();
        var cut = RenderAfterNavigate(ctx, "?error=google_auth_cancelled");

        Assert.That(cut.Markup, Does.Contain("Google sign-up was cancelled"));
    }

    [Test]
    public void Render_WithGoogleAuthFailedError_ShowsCorrectMessage()
    {
        using var ctx = CreateContext();
        var cut = RenderAfterNavigate(ctx, "?error=google_auth_failed");

        Assert.That(cut.Markup, Does.Contain("Google sign-up failed. Please try again"));
    }

    [Test]
    public void Render_WithGoogleNotConfiguredError_ShowsCorrectMessage()
    {
        using var ctx = CreateContext();
        var cut = RenderAfterNavigate(ctx, "?error=google_not_configured");

        Assert.That(cut.Markup, Does.Contain("Google sign-up is not configured yet"));
    }

    [Test]
    public void Render_WithLinkedInAuthCancelledError_ShowsCorrectMessage()
    {
        using var ctx = CreateContext();
        var cut = RenderAfterNavigate(ctx, "?error=linkedin_auth_cancelled");

        Assert.That(cut.Markup, Does.Contain("LinkedIn sign-up was cancelled"));
    }

    [Test]
    public void Render_WithLinkedInAuthFailedError_ShowsCorrectMessage()
    {
        using var ctx = CreateContext();
        var cut = RenderAfterNavigate(ctx, "?error=linkedin_auth_failed");

        Assert.That(cut.Markup, Does.Contain("LinkedIn sign-up failed. Please try again"));
    }

    [Test]
    public void Render_WithLinkedInNotConfiguredError_ShowsCorrectMessage()
    {
        using var ctx = CreateContext();
        var cut = RenderAfterNavigate(ctx, "?error=linkedin_not_configured");

        Assert.That(cut.Markup, Does.Contain("LinkedIn sign-up is not configured yet"));
    }

    [Test]
    public void Render_NoError_DoesNotShowStatusMessage()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        Assert.That(cut.FindAll(".status-error"), Is.Empty);
    }

    [Test]
    public void Render_ShowsLeftBrandPanel()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        Assert.That(cut.FindAll(".auth-brand-panel"), Has.Count.EqualTo(1));
    }

    [Test]
    public void Render_LeftPanel_ShowsMockUpLogoLinkToHome()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();
        var logo = cut.Find(".brand-logo");

        Assert.That(logo.GetAttribute("href"), Is.EqualTo("/"));
    }

    [Test]
    public void Render_LeftPanel_ShowsTierPills()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        Assert.That(cut.FindAll(".tier-pills"), Has.Count.EqualTo(1));
    }

    [Test]
    public void Render_LeftPanel_ShowsFreeTierPill()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        Assert.That(cut.Find(".tier-pills").TextContent, Does.Contain("Free"));
    }

    [Test]
    public void Render_LeftPanel_ShowsLimitedTierPill()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        Assert.That(cut.Find(".tier-pills").TextContent, Does.Contain("Limited"));
    }

    [Test]
    public void Render_LeftPanel_ShowsPremiumTierPill()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        Assert.That(cut.Find(".tier-pills").TextContent, Does.Contain("Premium"));
    }

    [Test]
    public void Render_LeftPanel_ShowsFeatureChecklist()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        Assert.That(cut.FindAll(".brand-features li"), Has.Count.GreaterThanOrEqualTo(4));
    }

    [Test]
    public void Render_ShowsFirstAndLastNameInFormRow()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();
        var formRow = cut.Find(".form-row");

        Assert.Multiple(() =>
        {
            Assert.That(formRow.QuerySelector("#firstName"), Is.Not.Null);
            Assert.That(formRow.QuerySelector("#lastName"), Is.Not.Null);
        });
    }

    [Test]
    public void Render_ShowsCreateAccountHeading()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        Assert.That(cut.Markup, Does.Contain("Create your account"));
    }

    [Test]
    public void Render_ShowsSubmitButton()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<Signup>();

        Assert.That(cut.FindAll(".btn-submit"), Has.Count.EqualTo(1));
    }
}
