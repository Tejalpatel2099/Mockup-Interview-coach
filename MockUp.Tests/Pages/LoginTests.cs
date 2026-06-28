using Bunit;
using Microsoft.AspNetCore.Components;
using MockUp.Components.Pages;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]
public class LoginTests
{
    [Test]
    public void Render_DoesNotThrow()
    {
        using var ctx = new TestContextNUnit();
        Assert.DoesNotThrow(() => ctx.Render<Login>());
    }

    [Test]
    public void Render_FormPostsToAuthLoginEndpoint()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<Login>();
        var form = cut.Find("form");

        Assert.Multiple(() =>
        {
            Assert.That(form.GetAttribute("method"), Is.EqualTo("post"));
            Assert.That(form.GetAttribute("action"), Is.EqualTo("/auth/login"));
        });
    }

    [Test]
    public void Render_ShowsRequiredFields()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<Login>();
        var username = cut.Find("#username");
        var password = cut.Find("#password");

        Assert.Multiple(() =>
        {
            Assert.That(username.GetAttribute("type"), Is.EqualTo("text"));
            Assert.That(username.HasAttribute("required"), Is.True);
            Assert.That(password.GetAttribute("type"), Is.EqualTo("password"));
            Assert.That(password.HasAttribute("required"), Is.True);
        });
    }

    [Test]
    public void Render_ShowsLinkToSignupPage()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<Login>();

        Assert.That(cut.Markup, Does.Contain("href=\"/signup\""));
    }

    [Test]
    public void Render_ShowsGoogleSignInButton()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<Login>();
        var googleButton = cut.Find("a.btn-google");

        Assert.Multiple(() =>
        {
            Assert.That(googleButton.GetAttribute("href"), Is.EqualTo("/auth/google?source=login"));
            Assert.That(googleButton.TextContent, Does.Contain("Log in with Google"));
        });
    }

    [Test]
    public void Render_ShowsLinkedInSignInButton()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<Login>();
        var linkedInButton = cut.Find("a.btn-linkedin");

        Assert.Multiple(() =>
        {
            Assert.That(linkedInButton.GetAttribute("href"), Is.EqualTo("/auth/linkedin?source=login"));
            Assert.That(linkedInButton.TextContent, Does.Contain("Log in with LinkedIn"));
            Assert.That(linkedInButton.QuerySelector(".linkedin-logo"), Is.Not.Null);
            Assert.That(linkedInButton.QuerySelector(".linkedin-badge"), Is.Not.Null);
        });
    }

    [Test]
    public void Render_NoErrorQueryParam_DoesNotShowStatusMessage()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<Login>();

        Assert.That(cut.FindAll(".status-message"), Is.Empty);
    }

    private static IRenderedComponent<Login> RenderAfterNavigate(TestContextNUnit ctx, string queryString)
    {
        var nav = (NavigationManager)ctx.Services.GetService(typeof(NavigationManager))!;
        nav.NavigateTo("/login" + queryString);
        return ctx.Render<Login>();
    }

    [Test]
    public void Render_WithInvalidCredentialsError_ShowsErrorMessage()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?error=invalid_credentials");

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".status-error"), Is.Not.Empty);
            Assert.That(cut.Markup, Does.Contain("Invalid username or password"));
        });
    }

    [Test]
    public void Render_WithSignInRequiredError_ShowsErrorMessage()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?error=sign_in_required");

        Assert.That(cut.Markup, Does.Contain("Please sign in to continue"));
    }

    [Test]
    public void Render_WithInvalidInputError_ShowsErrorMessage()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?error=invalid_input");

        Assert.That(cut.Markup, Does.Contain("Please enter a valid username and password"));
    }

    [Test]
    public void Render_WithGoogleAuthCancelledError_ShowsErrorMessage()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?error=google_auth_cancelled");

        Assert.That(cut.Markup, Does.Contain("Google log-in was cancelled"));
    }

    [Test]
    public void Render_WithGoogleAuthFailedError_ShowsErrorMessage()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?error=google_auth_failed");

        Assert.That(cut.Markup, Does.Contain("Google log-in failed. Please try again"));
    }

    [Test]
    public void Render_WithGoogleNotConfiguredError_ShowsErrorMessage()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?error=google_not_configured");

        Assert.That(cut.Markup, Does.Contain("Google log-in is not configured yet"));
    }

    [Test]
    public void Render_WithGoogleEmailExistsError_ShowsErrorMessage()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?error=google_email_exists");

        Assert.That(cut.Markup, Does.Contain("An account already exists with this email. Please log in with your username and password"));
    }

    [Test]
    public void Render_WithLinkedInAuthCancelledError_ShowsErrorMessage()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?error=linkedin_auth_cancelled");

        Assert.That(cut.Markup, Does.Contain("LinkedIn log-in was cancelled"));
    }

    [Test]
    public void Render_WithLinkedInAuthFailedError_ShowsErrorMessage()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?error=linkedin_auth_failed");

        Assert.That(cut.Markup, Does.Contain("LinkedIn log-in failed. Please try again"));
    }

    [Test]
    public void Render_WithLinkedInNotConfiguredError_ShowsErrorMessage()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?error=linkedin_not_configured");

        Assert.That(cut.Markup, Does.Contain("LinkedIn log-in is not configured yet"));
    }

    [Test]
    public void Render_WithLinkedInEmailExistsError_ShowsErrorMessage()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?error=linkedin_email_exists");

        Assert.That(cut.Markup, Does.Contain("An account already exists with this email. Please log in with your username and password"));
    }

    [Test]
    public void Render_WithUnknownError_DoesNotShowStatusMessage()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?error=made-up-code");

        Assert.That(cut.FindAll(".status-message"), Is.Empty);
    }

    [Test]
    public void Render_WithReturnUrl_PutsItInHiddenInput()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?returnUrl=%2Fdashboard");
        var hidden = cut.Find("input[name='returnUrl']");

        Assert.That(hidden.GetAttribute("value"), Is.EqualTo("/dashboard"));
    }

    [Test]
    public void Render_WithReturnUrl_AppendsItToGoogleLink()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?returnUrl=%2Finterviews%2Fnew");
        var googleButton = cut.Find("a.btn-google");

        Assert.That(googleButton.GetAttribute("href"), Is.EqualTo("/auth/google?source=login&returnUrl=%2Finterviews%2Fnew"));
    }

    [Test]
    public void Render_WithReturnUrl_AppendsItToLinkedInLink()
    {
        using var ctx = new TestContextNUnit();
        var cut = RenderAfterNavigate(ctx, "?returnUrl=%2Finterviews%2Fnew");
        var linkedInButton = cut.Find("a.btn-linkedin");

        Assert.That(linkedInButton.GetAttribute("href"), Is.EqualTo("/auth/linkedin?source=login&returnUrl=%2Finterviews%2Fnew"));
    }
}
