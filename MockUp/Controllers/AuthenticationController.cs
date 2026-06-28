using System.Globalization;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MockUp.Models;
using MockUp.Services;

namespace MockUp.Controllers;

/// <summary>
/// Handles user authentication and registration
/// </summary>
[AllowAnonymous]
[Route("auth")]
public sealed class AuthController : Controller
{
    private const string ExternalAuthenticationScheme = "MockUp.External";
    private const string LinkedInAuthenticationScheme = "LinkedIn";
    private const int MaxUsernameLength = 50;
    private const string LoginSource = "login";
    public const string SignupSource = "signup";
    public const string AuthSourceItemKey = "auth_source";
    public const string ReturnUrlItemKey = "return_url";

    private readonly AdminAuthenticationService _adminAuthenticationService;
    private readonly CustomerAuthenticationService _authenticationService;
    private readonly CustomerExternalLoginService _externalLoginService;
    private readonly IOptionsMonitor<GoogleOptions> _googleOptions;
    private readonly IOptionsMonitor<OAuthOptions> _linkedInOptions;
    private readonly CustomerSignupService _signupService;

    public AuthController(
        AdminAuthenticationService adminAuthenticationService,
        CustomerAuthenticationService authenticationService,
        CustomerExternalLoginService externalLoginService,
        IOptionsMonitor<GoogleOptions> googleOptions,
        IOptionsMonitor<OAuthOptions> linkedInOptions,
        CustomerSignupService signupService)
    {
        _adminAuthenticationService = adminAuthenticationService;
        _authenticationService = authenticationService;
        _externalLoginService = externalLoginService;
        _googleOptions = googleOptions;
        _linkedInOptions = linkedInOptions;
        _signupService = signupService;
    }

    // Generates Post endpoints for login, signup, and logout
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromForm] LoginRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return RedirectToLogin("invalid_input", request.ReturnUrl);
        }

        // Try admin credentials first (predefined in configuration)
        if (_adminAuthenticationService.ValidateCredentials(request.Username, request.Password))
        {
            await SignInAsync(_adminAuthenticationService.CreatePrincipal());
            return Redirect("/admin/dashboard");
        }

        // Fall through to customer authentication
        var customer = await _authenticationService.AuthenticateAsync(request.Username, request.Password, cancellationToken);
        if (customer is null)
        {
            return RedirectToLogin("invalid_credentials", request.ReturnUrl);
        }

        await SignInAsync(customer);
        return RedirectToReturnUrl(request.ReturnUrl);
    }

    // Generates post endpoint for signup
    // Redirects to tiers for customer to select a subscription plan
    [HttpPost("signup")]
    public async Task<IActionResult> Signup([FromForm] SignupRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Redirect("/signup?error=invalid_input");
        }

        var customer = new Customer
        {
            Username = request.Username.Trim(),
            Email = NormalizeEmail(request.Email),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            TierId = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        customer.PasswordHash = _authenticationService.HashPassword(customer, request.Password);

        try
        {
            var customerId = await _signupService.CreateAsync(customer, cancellationToken);
            customer.Id = customerId;
        }
        catch (DuplicateUsernameException)
        {
            return Redirect("/signup?error=duplicate_username");
        }
        catch (DuplicateCustomerEmailException)
        {
            return Redirect("/signup?error=duplicate_email");
        }
        catch
        {
            return Redirect("/signup?error=signup_failed");
        }

        await SignInAsync(customer);
        return Redirect("/tiers");
    }

    // Generates get endpoint to start Google OAuth flow
    [HttpGet("google")]
    public IActionResult GoogleLogin([FromQuery] string? returnUrl, [FromQuery] string? source = null)
    {
        var googleOptions = _googleOptions.Get(GoogleDefaults.AuthenticationScheme);
        if (string.IsNullOrWhiteSpace(googleOptions.ClientId) ||
            string.IsNullOrWhiteSpace(googleOptions.ClientSecret))
        {
            return RedirectToAuthPage("google_not_configured", source, returnUrl);
        }

        var normalizedSource = NormalizeAuthSource(source);
        var redirectUrl = Url.Action(nameof(GoogleCallback), "Auth", new { returnUrl, source = normalizedSource });
        var properties = new AuthenticationProperties
        {
            RedirectUri = redirectUrl
        };
        properties.Items[AuthSourceItemKey] = normalizedSource;
        if (!string.IsNullOrWhiteSpace(returnUrl))
        {
            properties.Items[ReturnUrlItemKey] = returnUrl;
        }

        return Challenge(properties, GoogleDefaults.AuthenticationScheme);
    }

    // Generates get endpoint for Google OAuth callback
    [HttpGet("google-callback")]
    public async Task<IActionResult> GoogleCallback([FromQuery] string? returnUrl, CancellationToken cancellationToken, [FromQuery] string? source = null)
    {
        var result = await HttpContext.AuthenticateAsync(ExternalAuthenticationScheme);
        if (!result.Succeeded || result.Principal is null)
        {
            return RedirectToAuthPage("google_auth_failed", source, returnUrl);
        }

        await HttpContext.SignOutAsync(ExternalAuthenticationScheme);

        var providerKey = result.Principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = result.Principal.FindFirstValue(ClaimTypes.Email);
        var emailVerified = result.Principal.FindFirstValue("email_verified");

        if (string.IsNullOrWhiteSpace(providerKey) ||
            string.IsNullOrWhiteSpace(email) ||
            !string.Equals(emailVerified, "true", StringComparison.OrdinalIgnoreCase))
        {
            return RedirectToAuthPage("google_auth_failed", source, returnUrl);
        }

        var customer = await _externalLoginService.FindByLoginAsync(
            CustomerExternalLoginService.GoogleProvider,
            providerKey,
            cancellationToken);

        if (customer is not null)
        {
            await SignInAsync(customer);
            return RedirectToReturnUrl(returnUrl);
        }

        var normalizedEmail = NormalizeEmail(email);
        var existingCustomer = await _authenticationService.FindByEmailAsync(normalizedEmail, cancellationToken);
        if (existingCustomer is not null)
        {
            return RedirectToLogin("google_email_exists", returnUrl);
        }

        try
        {
            customer = await _externalLoginService.CreateGoogleCustomerAsync(
                new GoogleSignInProfile(
                    providerKey,
                    normalizedEmail,
                    result.Principal.FindFirstValue(ClaimTypes.GivenName),
                    result.Principal.FindFirstValue(ClaimTypes.Surname)),
                cancellationToken);
        }
        catch (DuplicateCustomerEmailException)
        {
            return RedirectToLogin("google_email_exists", returnUrl);
        }
        catch
        {
            return RedirectToAuthPage("google_auth_failed", source, returnUrl);
        }

        await SignInAsync(customer);
        return Redirect("/tiers");
    }

    [HttpGet("linkedin")]
    public IActionResult LinkedInLogin([FromQuery] string? returnUrl, [FromQuery] string? source = null)
    {
        var linkedInOptions = _linkedInOptions.Get(LinkedInAuthenticationScheme);
        if (string.IsNullOrWhiteSpace(linkedInOptions.ClientId) ||
            string.IsNullOrWhiteSpace(linkedInOptions.ClientSecret))
        {
            return RedirectToAuthPage("linkedin_not_configured", source, returnUrl);
        }

        var normalizedSource = NormalizeAuthSource(source);
        var redirectUrl = Url.Action(nameof(LinkedInCallback), "Auth", new { returnUrl, source = normalizedSource });
        var properties = new AuthenticationProperties
        {
            RedirectUri = redirectUrl
        };
        properties.Items[AuthSourceItemKey] = normalizedSource;
        if (!string.IsNullOrWhiteSpace(returnUrl))
        {
            properties.Items[ReturnUrlItemKey] = returnUrl;
        }

        return Challenge(properties, LinkedInAuthenticationScheme);
    }

    [HttpGet("linkedin-callback")]
    public async Task<IActionResult> LinkedInCallback([FromQuery] string? returnUrl, CancellationToken cancellationToken, [FromQuery] string? source = null)
    {
        var result = await HttpContext.AuthenticateAsync(ExternalAuthenticationScheme);
        if (!result.Succeeded || result.Principal is null)
        {
            return RedirectToAuthPage("linkedin_auth_failed", source, returnUrl);
        }

        await HttpContext.SignOutAsync(ExternalAuthenticationScheme);

        var providerKey = result.Principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = result.Principal.FindFirstValue(ClaimTypes.Email);
        var emailVerified = result.Principal.FindFirstValue("email_verified");

        if (string.IsNullOrWhiteSpace(providerKey) ||
            string.IsNullOrWhiteSpace(email) ||
            string.Equals(emailVerified, "false", StringComparison.OrdinalIgnoreCase))
        {
            return RedirectToAuthPage("linkedin_auth_failed", source, returnUrl);
        }

        var customer = await _externalLoginService.FindByLoginAsync(
            CustomerExternalLoginService.LinkedInProvider,
            providerKey,
            cancellationToken);

        if (customer is not null)
        {
            await SignInAsync(customer);
            return RedirectToReturnUrl(returnUrl);
        }

        var normalizedEmail = NormalizeEmail(email);
        var existingCustomer = await _authenticationService.FindByEmailAsync(normalizedEmail, cancellationToken);
        if (existingCustomer is not null)
        {
            return RedirectToLogin("linkedin_email_exists", returnUrl);
        }

        try
        {
            customer = await CreateLinkedInCustomerAsync(
                providerKey,
                normalizedEmail,
                result.Principal.FindFirstValue(ClaimTypes.GivenName),
                result.Principal.FindFirstValue(ClaimTypes.Surname),
                cancellationToken);
        }
        catch (DuplicateCustomerEmailException)
        {
            return RedirectToLogin("linkedin_email_exists", returnUrl);
        }
        catch
        {
            return RedirectToAuthPage("linkedin_auth_failed", source, returnUrl);
        }

        await SignInAsync(customer);
        return Redirect("/tiers");
    }

    // Generated post endpoint for logout
    // Signs out the user and redirects to the login page
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Redirect("/login");
    }

    // Helper to sign customer using cookie authentication
    private Task SignInAsync(Customer customer)
        => SignInAsync(_authenticationService.CreatePrincipal(customer));

    // Shared cookie sign-in for any principal (admin or customer)
    private Task SignInAsync(ClaimsPrincipal principal)
        => HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = true
            });

    private IActionResult RedirectToReturnUrl(string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return Redirect("/dashboard");
    }

    // Helper to redirect to login page with error message
    private IActionResult RedirectToLogin(string error, string? returnUrl)
        => Redirect(BuildAuthPageRedirect(error, LoginSource, returnUrl));

    private IActionResult RedirectToAuthPage(string error, string? source, string? returnUrl)
        => Redirect(BuildAuthPageRedirect(error, source, returnUrl));

    public static string BuildAuthPageRedirect(string error, string? source, string? returnUrl)
    {
        var normalizedSource = NormalizeAuthSource(source);
        var page = normalizedSource == SignupSource ? "/signup" : "/login";
        var redirectUrl = $"{page}?error={Uri.EscapeDataString(error)}";

        if (normalizedSource == LoginSource && IsSafeLocalReturnUrl(returnUrl))
        {
            redirectUrl += $"&returnUrl={Uri.EscapeDataString(returnUrl!)}";
        }

        return redirectUrl;
    }

    private async Task<Customer> CreateLinkedInCustomerAsync(
        string providerKey,
        string email,
        string? firstName,
        string? lastName,
        CancellationToken cancellationToken)
    {
        var createdAt = DateTime.UtcNow;
        var baseUsername = BuildUsernameBase(email);
        var passwordHash = _authenticationService.HashPassword(new Customer(), Guid.NewGuid().ToString("N"));

        for (var suffix = 0; suffix < 10000; suffix++)
        {
            var username = suffix == 0
                ? baseUsername
                : AppendSuffix(baseUsername, suffix + 1);

            var customer = new Customer
            {
                Username = username,
                Email = email,
                FirstName = NormalizeName(firstName, username),
                LastName = NormalizeName(lastName, string.Empty),
                PasswordHash = passwordHash,
                TierId = 1,
                CreatedAt = createdAt,
                UpdatedAt = createdAt
            };

            try
            {
                customer.Id = await _signupService.CreateAsync(customer, cancellationToken);
            }
            catch (DuplicateUsernameException)
            {
                continue;
            }

            await _externalLoginService.CreateLoginAsync(
                customer.Id,
                CustomerExternalLoginService.LinkedInProvider,
                providerKey,
                cancellationToken);
            return customer;
        }

        throw new InvalidOperationException("Unable to generate a unique username for LinkedIn sign-in.");
    }

    private static string NormalizeAuthSource(string? source)
        => string.Equals(source, SignupSource, StringComparison.OrdinalIgnoreCase)
            ? SignupSource
            : LoginSource;

    private static bool IsSafeLocalReturnUrl(string? returnUrl)
        => !string.IsNullOrWhiteSpace(returnUrl) &&
            returnUrl.StartsWith('/') &&
            !returnUrl.StartsWith("//", StringComparison.Ordinal);

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static string BuildUsernameBase(string email)
    {
        var localPart = email.Split('@', 2)[0];
        var builder = new StringBuilder(localPart.Length);
        var lastWasSeparator = false;

        foreach (var character in localPart.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
                lastWasSeparator = false;
            }
            else if ((character is '.' or '_' or '-') && builder.Length > 0 && !lastWasSeparator)
            {
                builder.Append('_');
                lastWasSeparator = true;
            }
        }

        var username = builder.ToString().Trim('_');
        if (username.Length < 3)
        {
            username = "linkedin_user";
        }

        return username.Length <= MaxUsernameLength
            ? username
            : username[..MaxUsernameLength];
    }

    private static string AppendSuffix(string baseUsername, int suffix)
    {
        var suffixText = suffix.ToString(CultureInfo.InvariantCulture);
        var maxBaseLength = MaxUsernameLength - suffixText.Length;
        var trimmedBase = baseUsername.Length <= maxBaseLength
            ? baseUsername
            : baseUsername[..maxBaseLength];

        return trimmedBase + suffixText;
    }

    private static string NormalizeName(string? name, string fallback)
    {
        var value = name?.Trim();
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }
}
