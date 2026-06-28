using Bunit;
using MockUp.Components.Pages;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]
public class AboutTests
{

    /// <summary>
    /// Verifies the About page renders without throwing any exceptions
    /// </summary>
    [Test]
    public void Render_DoesNotThrow()
    {
        using var ctx = new TestContextNUnit();
        Assert.DoesNotThrow(() => ctx.Render<About>());
    }

    /// <summary>
    /// Verifies the about page displays the main heading
    /// </summary>
    [Test]
    public void Render_ShowsAboutHeading()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<About>();

        Assert.That(cut.Markup, Does.Contain("About MockUp"));
    }

    /// <summary>
    /// Verifies the about page contains navigation links to home, login and signup 
    /// </summary>
    [Test]
    public void Render_ShowsSiteNavigation()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<About>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("href=\"/\""));
            Assert.That(cut.Markup, Does.Contain("href=\"/login\""));
            Assert.That(cut.Markup, Does.Contain("href=\"/signup\""));
        });
    }
}
