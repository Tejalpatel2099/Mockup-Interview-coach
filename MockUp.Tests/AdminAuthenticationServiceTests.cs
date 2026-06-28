using System.Security.Claims;
using Microsoft.Extensions.Options;
using MockUp.Models;
using MockUp.Services;

namespace MockUp.Tests;

[TestFixture]
public class AdminAuthenticationServiceTests
{
    private static AdminAuthenticationService CreateService(string username = "admin", string password = "pass")
    {
        var options = Options.Create(new AdminOptions
        {
            Username = username,
            Password = password
        });
        return new AdminAuthenticationService(options);
    }

    [Test]
    public void Constructor_WithValidOptions_DoesNotThrow()
    {
        var options = Options.Create(new AdminOptions
        {
            Username = "admin",
            Password = "pass"
        });

        Assert.DoesNotThrow(() => new AdminAuthenticationService(options));
    }

    [Test]
    public void Constructor_WithNullOptions_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new AdminAuthenticationService(null!));
    }

    [Test]
    public void ValidateCredentials_WithMatchingUsernameAndPassword_ReturnsTrue()
    {
        var service = CreateService("admin", "secret");

        var result = service.ValidateCredentials("admin", "secret");

        Assert.That(result, Is.True);
    }

    [Test]
    public void ValidateCredentials_TrimsUsernameWhitespace()
    {
        var service = CreateService("admin", "secret");

        var result = service.ValidateCredentials("  admin  ", "secret");

        Assert.That(result, Is.True);
    }

    [Test]
    public void ValidateCredentials_WithWrongUsername_ReturnsFalse()
    {
        var service = CreateService("admin", "secret");

        var result = service.ValidateCredentials("wrong", "secret");

        Assert.That(result, Is.False);
    }

    [Test]
    public void ValidateCredentials_WithWrongPassword_ReturnsFalse()
    {
        var service = CreateService("admin", "secret");

        var result = service.ValidateCredentials("admin", "wrong");

        Assert.That(result, Is.False);
    }

    [Test]
    public void ValidateCredentials_WithCaseSensitiveUsername_ReturnsFalse()
    {
        // Username comparison is StringComparison.Ordinal (case-sensitive)
        var service = CreateService("admin", "secret");

        var result = service.ValidateCredentials("ADMIN", "secret");

        Assert.That(result, Is.False);
    }

    [Test]
    public void ValidateCredentials_WithEmptyUsername_ReturnsFalse()
    {
        var service = CreateService("admin", "secret");

        var result = service.ValidateCredentials(string.Empty, "secret");

        Assert.That(result, Is.False);
    }

    [Test]
    public void ValidateCredentials_WithEmptyPassword_ReturnsFalse()
    {
        var service = CreateService("admin", "secret");

        var result = service.ValidateCredentials("admin", string.Empty);

        Assert.That(result, Is.False);
    }

    [Test]
    public void ValidateCredentials_WithWhitespaceInputs_ReturnsFalse()
    {
        var service = CreateService("admin", "secret");

        var result = service.ValidateCredentials("   ", "   ");

        Assert.That(result, Is.False);
    }

    [Test]
    public void ValidateCredentials_WhenAdminOptionsHasNoUsername_ReturnsFalse()
    {
        // When the team hasn't configured admin credentials, admin login should be disabled.
        var service = CreateService(string.Empty, "secret");

        var result = service.ValidateCredentials("admin", "secret");

        Assert.That(result, Is.False);
    }

    [Test]
    public void ValidateCredentials_WhenAdminOptionsHasNoPassword_ReturnsFalse()
    {
        var service = CreateService("admin", string.Empty);

        var result = service.ValidateCredentials("admin", "anything");

        Assert.That(result, Is.False);
    }

    [Test]
    public void CreatePrincipal_BuildsAuthenticatedIdentityWithAdminRole()
    {
        var service = CreateService("admin", "secret");

        var principal = service.CreatePrincipal();

        Assert.Multiple(() =>
        {
            Assert.That(principal.Identity?.IsAuthenticated, Is.True);
            Assert.That(principal.FindFirst(ClaimTypes.Name)?.Value, Is.EqualTo("admin"));
            Assert.That(principal.FindFirst(ClaimTypes.Role)?.Value, Is.EqualTo(AdminAuthenticationService.AdminRole));
            Assert.That(principal.IsInRole(AdminAuthenticationService.AdminRole), Is.True);
        });
    }

    [Test]
    public void CreatePrincipal_RoleConstantIsAdmin()
    {
        // The role string is part of the public contract used by [Authorize(Roles = "Admin")].
        Assert.That(AdminAuthenticationService.AdminRole, Is.EqualTo("Admin"));
    }
}
