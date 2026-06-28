using Bunit;
using Microsoft.AspNetCore.Components;
using MockUp.Components;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Components;

[TestFixture]
public class RedirectToLoginTests
{
    [Test]
    public void Render_DoesNotThrow()
    {
        using var ctx = new TestContextNUnit();
        Assert.DoesNotThrow(() => ctx.Render<RedirectToLogin>());
    }

    [Test]
    public void Render_NavigatesToLoginWithSignInRequiredError()
    {
        using var ctx = new TestContextNUnit();
        var nav = (NavigationManager)ctx.Services.GetService(typeof(NavigationManager))!;

        ctx.Render<RedirectToLogin>();

        Assert.Multiple(() =>
        {
            Assert.That(nav.Uri, Does.Contain("/login"));
            Assert.That(nav.Uri, Does.Contain("error=sign_in_required"));
        });
    }

    [Test]
    public void Render_PreservesCurrentPathAsReturnUrl()
    {
        using var ctx = new TestContextNUnit();
        var nav = (NavigationManager)ctx.Services.GetService(typeof(NavigationManager))!;
        nav.NavigateTo("/dashboard");

        ctx.Render<RedirectToLogin>();

        // returnUrl is URL-encoded — %2F is "/"
        Assert.That(nav.Uri, Does.Contain("returnUrl=%2Fdashboard"));
    }

    [Test]
    public void Render_OnlyNavigatesOnce_EvenAcrossReRenders()
    {
        using var ctx = new TestContextNUnit();
        var nav = (NavigationManager)ctx.Services.GetService(typeof(NavigationManager))!;

        var cut = ctx.Render<RedirectToLogin>();
        var firstUri = nav.Uri;

        // Force a re-render — the _navigated guard should prevent another navigation
        cut.Render();
        cut.Render();

        Assert.That(nav.Uri, Is.EqualTo(firstUri));
    }
}
