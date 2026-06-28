using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using MockUp.Components.Layout;
using System.Reflection;
using System.Security.Principal;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Components;

[TestFixture]
public class LandingLayoutTests
{
    [Test]
    public void Render_DoesNotThrow()
    {
        using var ctx = new TestContextNUnit();
        Assert.DoesNotThrow(() => ctx.Render<LandingLayout>());
    }

    [Test]
    public void Render_BodyPlaceholder_RendersChildContent()
    {
        using var ctx = new TestContextNUnit();
        var bodyContent = (RenderFragment)(builder =>
        {
            builder.OpenElement(0, "p");
            builder.AddContent(1, "child content");
            builder.CloseElement();
        });

        var cut = ctx.Render<LandingLayout>(p => p.Add(l => l.Body, bodyContent));

        Assert.That(cut.Markup, Does.Contain("child content"));
    }
}

[TestFixture]
public class MainLayoutTests
{
    [Test]
    public void Render_DoesNotThrow()
    {
        using var ctx = new TestContextNUnit();
        Assert.DoesNotThrow(() => ctx.Render<MainLayout>());
    }

    [Test]
    public void Render_ShowsSidebarAndAboutLink()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<MainLayout>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".sidebar"), Is.Not.Empty);
            Assert.That(cut.Markup, Does.Contain("About"));
        });
    }

    [Test]
    public void Render_BodyPlaceholder_RendersChildContent()
    {
        using var ctx = new TestContextNUnit();
        var bodyContent = (RenderFragment)(builder =>
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "id", "child");
            builder.AddContent(2, "rendered child");
            builder.CloseElement();
        });

        var cut = ctx.Render<MainLayout>(p => p.Add(l => l.Body, bodyContent));

        Assert.That(cut.Markup, Does.Contain("rendered child"));
    }
}

[TestFixture]
public class AdminLayoutTests
{
    [Test]
    public void Render_WhenAuthorized_ShowsAdminNavigationAndBody()
    {
        using var ctx = new TestContextNUnit();
        var auth = ctx.AddAuthorization();
        auth.SetAuthorized(" admin.user ", AuthorizationState.Authorized);
        auth.SetRoles("Admin");
        var bodyContent = (RenderFragment)(builder =>
        {
            builder.OpenElement(0, "section");
            builder.AddAttribute(1, "id", "admin-child");
            builder.AddContent(2, "admin body");
            builder.CloseElement();
        });

        var cut = ctx.Render<AdminLayout>(p => p.Add(l => l.Body, bodyContent));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".admin-sidebar"), Is.Not.Empty);
            Assert.That(cut.Markup, Does.Contain("Dashboard"));
            Assert.That(cut.Markup, Does.Contain("Customers"));
            Assert.That(cut.Markup, Does.Contain("Transactions"));
            Assert.That(cut.Markup, Does.Contain("Services"));
            Assert.That(cut.Markup, Does.Contain("admin body"));
            Assert.That(cut.Find(".admin-avatar").TextContent, Is.EqualTo("A"));
            Assert.That(cut.Find("form").GetAttribute("action"), Is.EqualTo("/auth/logout"));
        });
    }

    [Test]
    public void Render_WhenAuthorizedWithoutName_UsesDefaultAdminInitial()
    {
        using var ctx = new TestContextNUnit();
        var auth = ctx.AddAuthorization();
        auth.SetAuthorized(string.Empty, AuthorizationState.Authorized);
        auth.SetRoles("Admin");

        var cut = ctx.Render<AdminLayout>();

        Assert.That(cut.Find(".admin-avatar").TextContent, Is.EqualTo("A"));
    }

    [Test]
    public void Render_WhenAuthorizedIdentityHasNoNameClaim_RendersBlankNameAndDefaultInitial()
    {
        var method = typeof(AdminLayout).GetMethod("GetDisplayName", BindingFlags.NonPublic | BindingFlags.Static);

        Assert.That(method, Is.Not.Null);
        Assert.That(method!.Invoke(null, [null]), Is.EqualTo(string.Empty));
    }

    [Test]
    public void GetDisplayName_WhenIdentityHasName_ReturnsName()
    {
        var method = typeof(AdminLayout).GetMethod("GetDisplayName", BindingFlags.NonPublic | BindingFlags.Static);
        var identity = new GenericIdentity("admin.user", "Test");

        Assert.That(method, Is.Not.Null);
        Assert.That(method!.Invoke(null, [identity]), Is.EqualTo("admin.user"));
    }

    [Test]
    public void Render_WhenNotAuthorized_HidesSidebarAndBody()
    {
        using var ctx = new TestContextNUnit();
        var auth = ctx.AddAuthorization();
        auth.SetAuthorized(string.Empty, AuthorizationState.Unauthorized);
        var bodyContent = (RenderFragment)(builder => builder.AddContent(0, "hidden body"));

        var cut = ctx.Render<AdminLayout>(p => p.Add(l => l.Body, bodyContent));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".admin-sidebar"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("hidden body"));
        });
    }
}

[TestFixture]
public class NavMenuTests
{
    [Test]
    public void Render_DoesNotThrow()
    {
        using var ctx = new TestContextNUnit();
        Assert.DoesNotThrow(() => ctx.Render<NavMenu>());
    }

    [Test]
    public void Render_ShowsBrandName()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<NavMenu>();

        Assert.That(cut.Markup, Does.Contain("MockUp"));
    }

    [Test]
    public void Render_IncludesHomeAndSignupLinks()
    {
        using var ctx = new TestContextNUnit();
        var cut = ctx.Render<NavMenu>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Home"));
            Assert.That(cut.Markup, Does.Contain("Sign Up"));
        });
    }
}
