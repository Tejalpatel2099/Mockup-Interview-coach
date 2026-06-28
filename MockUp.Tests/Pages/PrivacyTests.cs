using Bunit;
using MockUp.Components.Pages;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]
public class PrivacyTests
{
    [Test]
    public void Render_ShowsAllSectionHeadings()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<Privacy>();

        var markup = cut.Markup;
        Assert.Multiple(() =>
        {
            Assert.That(markup, Does.Contain("Privacy Policy"));
            Assert.That(markup, Does.Contain("Data We Collect"));
            Assert.That(markup, Does.Contain("How We Use Your Data"));
            Assert.That(markup, Does.Contain("Third-Party Services"));
            Assert.That(markup, Does.Contain("Where Your Data Is Stored"));
            Assert.That(markup, Does.Contain("Your Rights"));
        });
    }

    [Test]
    public void Render_CoversRequiredDisclosures()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<Privacy>();

        var markup = cut.Markup;
        Assert.Multiple(() =>
        {
            Assert.That(markup, Does.Contain("name"));
            Assert.That(markup, Does.Contain("email"));
            Assert.That(markup, Does.Contain("MySQL"));
            Assert.That(markup, Does.Contain("MongoDB"));
            Assert.That(markup, Does.Contain("OpenAI"));
            Assert.That(markup, Does.Contain("Google"));
        });
    }

    [Test]
    public void Render_LinksBackToHome()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<Privacy>();

        // At least one anchor must navigate back to the home route.
        Assert.That(cut.FindAll("a[href='/']"), Is.Not.Empty);
    }

    [Test]
    public void Render_ShowsThirdPartyPolicyLinks()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<Privacy>();

        var markup = cut.Markup;
        Assert.Multiple(() =>
        {
            Assert.That(markup, Does.Contain("openai.com"));
            Assert.That(markup, Does.Contain("policies.google.com"));
        });
    }
}