using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;
using MockUp.Models;

namespace MockUp.Services;

/// <summary>
/// Validates the predefined admin credentials and builds an admin principal.
/// </summary>
public sealed class AdminAuthenticationService
{
    public const string AdminRole = "Admin";

    private readonly AdminOptions _adminOptions;

    public AdminAuthenticationService(IOptions<AdminOptions> adminOptions)
    {
        ArgumentNullException.ThrowIfNull(adminOptions);
        _adminOptions = adminOptions.Value;
    }

    public bool ValidateCredentials(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            return false;
        }

        // No admin configured means admin login is disabled
        if (string.IsNullOrEmpty(_adminOptions.Username) || string.IsNullOrEmpty(_adminOptions.Password))
        {
            return false;
        }

        return string.Equals(username.Trim(), _adminOptions.Username, StringComparison.Ordinal)
            && string.Equals(password, _adminOptions.Password, StringComparison.Ordinal);
    }

    public ClaimsPrincipal CreatePrincipal()
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, _adminOptions.Username),
            new(ClaimTypes.Role, AdminRole)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }
}
