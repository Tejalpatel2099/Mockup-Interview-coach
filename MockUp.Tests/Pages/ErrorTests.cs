using Bunit;
using Microsoft.AspNetCore.Http;
using MockUp.Components.Pages;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]
public class ErrorTests
{
    [Test]
    public void Render_DoesNotThrow()
    {
        using var ctx = new TestContextNUnit();
        Assert.DoesNotThrow(() => ctx.Render<Error>());
    }

    [Test]
    public void Render_ShowsErrorHeading()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<Error>();

        Assert.That(cut.Markup, Does.Contain("Error."));
        Assert.That(cut.Markup, Does.Contain("An error occurred while processing your request."));
    }

    [Test]
    public void Render_WithoutHttpContext_DoesNotShowRequestId()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<Error>();

        // ShowRequestId is false when no HttpContext is supplied and no Activity is current.
        Assert.That(cut.Markup, Does.Not.Contain("Request ID:"));
    }

    [Test]
    public void Render_ShowsDevelopmentModeNotice()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<Error>();

        Assert.That(cut.Markup, Does.Contain("Development Mode"));
        Assert.That(cut.Markup, Does.Contain("ASPNETCORE_ENVIRONMENT"));
    }

    [Test]
    public void Render_WithHttpContextProvidingTraceId_ShowsRequestIdSection()
    {
        using var ctx = new TestContextNUnit();
        var http = new DefaultHttpContext { TraceIdentifier = "trace-abc" };

        var cut = ctx.Render<Error>(parameters => parameters.AddCascadingValue<HttpContext>(http));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Request ID:"));
            Assert.That(cut.Markup, Does.Contain("trace-abc"));
        });
    }
}
