using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using MockUp.Controllers;
using MockUp.Models;
using MockUp.Services;
using Moq;

namespace MockUp.Tests;

[TestFixture]
public class AuthControllerTests
{
    private const string AdminUsername = "admin";
    private const string AdminPassword = "adminpass";
    private const string FakeConnectionString = "Server=localhost;Database=test;";

    private WebApplicationFactory<Program> CreateFactory(
        Customer? authenticateReturns = null,
        int signupReturnsId = 0,
        Exception? signupThrows = null,
        Action<Mock<CustomerAuthenticationService>>? authMockCustomization = null,
        Action<Mock<CustomerSignupService>>? signupMockCustomization = null)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");

            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = FakeConnectionString,
                    ["Admin:Username"] = AdminUsername,
                    ["Admin:Password"] = AdminPassword,
                    ["Authentication:Google:ClientId"] = "test-client-id",
                    ["Authentication:Google:ClientSecret"] = "test-client-secret",
                    ["Authentication:LinkedIn:ClientId"] = "linkedin-client-id",
                    ["Authentication:LinkedIn:ClientSecret"] = "linkedin-client-secret"
                });
            });

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<CustomerAuthenticationService>();
                services.AddScoped(sp =>
                {
                    var configuration = sp.GetRequiredService<IConfiguration>();
                    var mock = new Mock<CustomerAuthenticationService>(configuration);
                    mock.Setup(s => s.AuthenticateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                        .ReturnsAsync(authenticateReturns);
                    authMockCustomization?.Invoke(mock);
                    return mock.Object;
                });

                services.RemoveAll<CustomerSignupService>();
                services.AddScoped(sp =>
                {
                    var configuration = sp.GetRequiredService<IConfiguration>();
                    var mock = new Mock<CustomerSignupService>(configuration);
                    if (signupThrows is not null)
                    {
                        mock.Setup(s => s.CreateAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()))
                            .ThrowsAsync(signupThrows);
                    }
                    else
                    {
                        mock.Setup(s => s.CreateAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()))
                            .ReturnsAsync(signupReturnsId);
                    }

                    signupMockCustomization?.Invoke(mock);
                    return mock.Object;
                });
            });
        });
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory)
        => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static FormUrlEncodedContent FormBody(params (string key, string value)[] pairs)
        => new(pairs.Select(p => new KeyValuePair<string, string>(p.key, p.value)));

    private static AuthController CreateController(
        AuthenticateResult? authenticateResult = null,
        GoogleOptions? googleOptions = null,
        OAuthOptions? linkedInOptions = null,
        Customer? linkedExternalCustomer = null,
        Customer? existingEmailCustomer = null,
        Customer? createdGoogleCustomer = null,
        Exception? createGoogleThrows = null,
        Mock<IAuthenticationService>? authenticationMock = null,
        Mock<CustomerAuthenticationService>? customerAuthMock = null,
        Mock<CustomerExternalLoginService>? externalLoginMock = null,
        Mock<CustomerSignupService>? signupMock = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = FakeConnectionString
            })
            .Build();

        var authService = authenticationMock ?? new Mock<IAuthenticationService>();
        authService
            .Setup(s => s.AuthenticateAsync(It.IsAny<HttpContext>(), It.IsAny<string>()))
            .ReturnsAsync(authenticateResult ?? AuthenticateResult.Fail("external auth failed"));
        authService
            .Setup(s => s.SignInAsync(It.IsAny<HttpContext>(), It.IsAny<string>(), It.IsAny<ClaimsPrincipal>(), It.IsAny<AuthenticationProperties?>()))
            .Returns(Task.CompletedTask);
        authService
            .Setup(s => s.SignOutAsync(It.IsAny<HttpContext>(), It.IsAny<string>(), It.IsAny<AuthenticationProperties?>()))
            .Returns(Task.CompletedTask);

        var services = new ServiceCollection()
            .AddSingleton(authService.Object)
            .BuildServiceProvider();

        var adminOptions = Options.Create(new AdminOptions
        {
            Username = AdminUsername,
            Password = AdminPassword
        });

        var ownsCustomerAuthMock = customerAuthMock is null;
        customerAuthMock ??= new Mock<CustomerAuthenticationService>(config);
        if (ownsCustomerAuthMock)
        {
            customerAuthMock
                .Setup(s => s.FindByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(existingEmailCustomer);
        }

        var ownsExternalLoginMock = externalLoginMock is null;
        externalLoginMock ??= new Mock<CustomerExternalLoginService>(config);
        if (ownsExternalLoginMock)
        {
            externalLoginMock
                .Setup(s => s.FindByLoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(linkedExternalCustomer);
            externalLoginMock
                .Setup(s => s.CreateLoginAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            if (createGoogleThrows is not null)
            {
                externalLoginMock
                    .Setup(s => s.CreateGoogleCustomerAsync(It.IsAny<GoogleSignInProfile>(), It.IsAny<CancellationToken>()))
                    .ThrowsAsync(createGoogleThrows);
            }
            else
            {
                externalLoginMock
                    .Setup(s => s.CreateGoogleCustomerAsync(It.IsAny<GoogleSignInProfile>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(createdGoogleCustomer ?? new Customer
                    {
                        Id = 99,
                        Username = "new_google_user",
                        Email = "new@example.com"
                    });
            }
        }

        var ownsSignupMock = signupMock is null;
        signupMock ??= new Mock<CustomerSignupService>(config);
        if (ownsSignupMock)
        {
            signupMock
                .Setup(s => s.CreateAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(101);
        }

        var googleOptionsMock = new Mock<IOptionsMonitor<GoogleOptions>>();
        googleOptionsMock
            .Setup(o => o.Get(GoogleDefaults.AuthenticationScheme))
            .Returns(googleOptions ?? new GoogleOptions { ClientId = "test-client-id", ClientSecret = "test-client-secret" });

        var linkedInOptionsMock = new Mock<IOptionsMonitor<OAuthOptions>>();
        linkedInOptionsMock
            .Setup(o => o.Get("LinkedIn"))
            .Returns(linkedInOptions ?? new OAuthOptions { ClientId = "linkedin-client-id", ClientSecret = "linkedin-client-secret" });

        var controller = new AuthController(
            new AdminAuthenticationService(adminOptions),
            customerAuthMock.Object,
            externalLoginMock.Object,
            googleOptionsMock.Object,
            linkedInOptionsMock.Object,
            signupMock.Object);

        var httpContext = new DefaultHttpContext
        {
            RequestServices = services
        };
        httpContext.Request.Scheme = "http";
        httpContext.Request.Host = new HostString("localhost");

        var actionContext = new ActionContext(httpContext, new RouteData(), new ControllerActionDescriptor());
        controller.ControllerContext = new ControllerContext(actionContext);
        controller.Url = new UrlHelper(actionContext);

        return controller;
    }

    private static AuthenticateResult SuccessfulGoogleResult(
        string? providerKey = "google-subject",
        string? email = "new@example.com",
        string? emailVerified = "true",
        string? firstName = "New",
        string? lastName = "User")
        => SuccessfulExternalResult(GoogleDefaults.AuthenticationScheme, providerKey, email, emailVerified, firstName, lastName);

    private static AuthenticateResult SuccessfulLinkedInResult(
        string? providerKey = "linkedin-subject",
        string? email = "new@example.com",
        string? emailVerified = null,
        string? firstName = "New",
        string? lastName = "User")
        => SuccessfulExternalResult("LinkedIn", providerKey, email, emailVerified, firstName, lastName);

    private static AuthenticateResult SuccessfulExternalResult(
        string authenticationType,
        string? providerKey,
        string? email,
        string? emailVerified,
        string? firstName,
        string? lastName)
    {
        var claims = new List<Claim>();
        if (providerKey is not null)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, providerKey));
        }

        if (email is not null)
        {
            claims.Add(new Claim(ClaimTypes.Email, email));
        }

        if (emailVerified is not null)
        {
            claims.Add(new Claim("email_verified", emailVerified));
        }

        if (firstName is not null)
        {
            claims.Add(new Claim(ClaimTypes.GivenName, firstName));
        }

        if (lastName is not null)
        {
            claims.Add(new Claim(ClaimTypes.Surname, lastName));
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType));
        var ticket = new AuthenticationTicket(principal, "MockUp.External");
        return AuthenticateResult.Success(ticket);
    }

    private static bool HasClaimValue(ClaimsPrincipal principal, string claimType, string value)
        => principal.FindFirst(claimType)?.Value == value;

    [Test]
    public async Task Login_WithMissingFields_RedirectsToLoginWithInvalidInputError()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory);

        var response = await client.PostAsync("/auth/login", FormBody(("Username", ""), ("Password", "")));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.OriginalString, Does.Contain("/login"));
            Assert.That(response.Headers.Location?.OriginalString, Does.Contain("invalid_input"));
        });
    }

    [Test]
    public async Task Login_WithAdminCredentials_RedirectsToAdminDashboard()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory);

        var response = await client.PostAsync("/auth/login", FormBody(
            ("Username", AdminUsername),
            ("Password", AdminPassword)));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.OriginalString, Is.EqualTo("/admin/dashboard"));
        });
    }

    [Test]
    public async Task Login_WithUnknownCustomer_RedirectsToLoginWithInvalidCredentialsError()
    {
        using var factory = CreateFactory(authenticateReturns: null);
        using var client = CreateClient(factory);

        var response = await client.PostAsync("/auth/login", FormBody(
            ("Username", "ghost"),
            ("Password", "anything")));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.OriginalString, Does.Contain("/login"));
            Assert.That(response.Headers.Location?.OriginalString, Does.Contain("invalid_credentials"));
        });
    }

    [Test]
    public async Task Login_WithValidCustomer_RedirectsToDashboard()
    {
        var customer = new Customer
        {
            Id = 7,
            Username = "alice",
            Email = "alice@example.com"
        };
        using var factory = CreateFactory(authenticateReturns: customer);
        using var client = CreateClient(factory);

        var response = await client.PostAsync("/auth/login", FormBody(
            ("Username", "alice"),
            ("Password", "valid-password")));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.OriginalString, Is.EqualTo("/dashboard"));
        });
    }

    [Test]
    public async Task Login_WithValidCustomerAndReturnUrl_RedirectsToReturnUrl()
    {
        var customer = new Customer { Id = 7, Username = "alice", Email = "alice@example.com" };
        using var factory = CreateFactory(authenticateReturns: customer);
        using var client = CreateClient(factory);

        var response = await client.PostAsync("/auth/login", FormBody(
            ("Username", "alice"),
            ("Password", "valid-password"),
            ("ReturnUrl", "/interviews/new")));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.OriginalString, Is.EqualTo("/interviews/new"));
        });
    }

    [Test]
    public async Task Signup_WithMissingFields_RedirectsToSignupWithInvalidInputError()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory);

        var response = await client.PostAsync("/auth/signup", FormBody(
            ("Username", ""),
            ("Email", ""),
            ("FirstName", ""),
            ("LastName", ""),
            ("Password", "")));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.OriginalString, Does.Contain("/signup"));
            Assert.That(response.Headers.Location?.OriginalString, Does.Contain("invalid_input"));
        });
    }

    [Test]
    public async Task Signup_WithDuplicateUsername_RedirectsToSignupWithDuplicateError()
    {
        using var factory = CreateFactory(signupThrows: new DuplicateUsernameException("alice"));
        using var client = CreateClient(factory);

        var response = await client.PostAsync("/auth/signup", FormBody(
            ("Username", "alice"),
            ("Email", "alice@example.com"),
            ("FirstName", "Alice"),
            ("LastName", "Anders"),
            ("Password", "longenough123")));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.OriginalString, Does.Contain("/signup"));
            Assert.That(response.Headers.Location?.OriginalString, Does.Contain("duplicate_username"));
        });
    }

    [Test]
    public async Task Signup_WithDuplicateEmail_RedirectsToSignupWithDuplicateEmailError()
    {
        using var factory = CreateFactory(signupThrows: new DuplicateCustomerEmailException("alice@example.com"));
        using var client = CreateClient(factory);

        var response = await client.PostAsync("/auth/signup", FormBody(
            ("Username", "alice"),
            ("Email", "alice@example.com"),
            ("FirstName", "Alice"),
            ("LastName", "Anders"),
            ("Password", "longenough123")));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.OriginalString, Does.Contain("/signup"));
            Assert.That(response.Headers.Location?.OriginalString, Does.Contain("duplicate_email"));
        });
    }

    [Test]
    public async Task Signup_WithUnexpectedError_RedirectsToSignupWithSignupFailedError()
    {
        using var factory = CreateFactory(signupThrows: new InvalidOperationException("boom"));
        using var client = CreateClient(factory);

        var response = await client.PostAsync("/auth/signup", FormBody(
            ("Username", "alice"),
            ("Email", "alice@example.com"),
            ("FirstName", "Alice"),
            ("LastName", "Anders"),
            ("Password", "longenough123")));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.OriginalString, Does.Contain("/signup"));
            Assert.That(response.Headers.Location?.OriginalString, Does.Contain("signup_failed"));
        });
    }

    [Test]
    public async Task Signup_WithValidPayload_PersistsAndRedirectsToTiers()
    {
        using var factory = CreateFactory(signupReturnsId: 42);
        using var client = CreateClient(factory);

        var response = await client.PostAsync("/auth/signup", FormBody(
            ("Username", "newuser"),
            ("Email", "new@example.com"),
            ("FirstName", "New"),
            ("LastName", "User"),
            ("Password", "longenough123")));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.OriginalString, Is.EqualTo("/tiers"));
        });
    }

    [Test]
    public async Task Signup_WithValidPayload_NormalizesEmailBeforePersisting()
    {
        Customer? savedCustomer = null;
        using var factory = CreateFactory(
            signupReturnsId: 42,
            signupMockCustomization: mock =>
            {
                mock.Setup(s => s.CreateAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()))
                    .Callback<Customer, CancellationToken>((customer, _) => savedCustomer = customer)
                    .ReturnsAsync(42);
            });
        using var client = CreateClient(factory);

        await client.PostAsync("/auth/signup", FormBody(
            ("Username", "newuser"),
            ("Email", " New@Example.COM "),
            ("FirstName", "New"),
            ("LastName", "User"),
            ("Password", "longenough123")));

        Assert.That(savedCustomer?.Email, Is.EqualTo("new@example.com"));
    }

    [Test]
    public async Task GoogleLogin_StartsGoogleChallenge()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync("/auth/google?returnUrl=%2Fdashboard&source=login");

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.Host, Does.Contain("google"));
        });
    }

    [Test]
    public void GoogleLogin_WithMissingGoogleCredentials_RedirectsToAuthPageConfigurationError()
    {
        var controller = CreateController(googleOptions: new GoogleOptions());

        var result = controller.GoogleLogin("/dashboard", AuthController.SignupSource);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/signup?error=google_not_configured"));
    }

    [Test]
    public async Task GoogleCallback_WithFailedExternalAuthentication_RedirectsToSignupWithError()
    {
        var controller = CreateController(authenticateResult: AuthenticateResult.Fail("no ticket"));

        var result = await controller.GoogleCallback("/dashboard", CancellationToken.None, AuthController.SignupSource);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/signup?error=google_auth_failed"));
    }

    [Test]
    public async Task GoogleCallback_WithMissingProviderKey_RedirectsToLoginWithError()
    {
        var controller = CreateController(authenticateResult: SuccessfulGoogleResult(providerKey: null));

        var result = await controller.GoogleCallback(null, CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/login?error=google_auth_failed"));
    }

    [Test]
    public async Task GoogleCallback_WithMissingEmail_RedirectsToLoginWithError()
    {
        var controller = CreateController(authenticateResult: SuccessfulGoogleResult(email: null));

        var result = await controller.GoogleCallback(null, CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/login?error=google_auth_failed"));
    }

    [Test]
    public async Task GoogleCallback_WithUnverifiedEmail_RedirectsToLoginWithError()
    {
        var controller = CreateController(authenticateResult: SuccessfulGoogleResult(emailVerified: "false"));

        var result = await controller.GoogleCallback(null, CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/login?error=google_auth_failed"));
    }

    [Test]
    public async Task GoogleCallback_WithExistingLinkedCustomer_SignsInAndRedirectsToReturnUrl()
    {
        var authenticationMock = new Mock<IAuthenticationService>();
        var linkedCustomer = new Customer
        {
            Id = 42,
            Username = "linked",
            Email = "linked@example.com"
        };
        var controller = CreateController(
            authenticateResult: SuccessfulGoogleResult(email: linkedCustomer.Email),
            linkedExternalCustomer: linkedCustomer,
            authenticationMock: authenticationMock);

        var result = await controller.GoogleCallback("/interviews/new", CancellationToken.None);

        Assert.That(result, Is.TypeOf<LocalRedirectResult>());
        var redirect = (LocalRedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/interviews/new"));
        authenticationMock.Verify(s => s.SignInAsync(
            It.IsAny<HttpContext>(),
            It.IsAny<string>(),
            It.Is<ClaimsPrincipal>(p => HasClaimValue(p, ClaimTypes.Name, "linked")),
            It.IsAny<AuthenticationProperties?>()), Times.Once);
    }

    [Test]
    public async Task GoogleCallback_WithExistingUnlinkedEmail_RedirectsToLoginWithEmailExists()
    {
        var existingCustomer = new Customer
        {
            Id = 43,
            Username = "passworduser",
            Email = "existing@example.com"
        };
        var controller = CreateController(
            authenticateResult: SuccessfulGoogleResult(email: " Existing@Example.COM "),
            existingEmailCustomer: existingCustomer);

        var result = await controller.GoogleCallback("/dashboard", CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/login?error=google_email_exists&returnUrl=%2Fdashboard"));
    }

    [Test]
    public async Task GoogleCallback_WithNewGoogleUser_CreatesCustomerSignsInAndRedirectsToTiers()
    {
        var authenticationMock = new Mock<IAuthenticationService>();
        var externalLoginMock = new Mock<CustomerExternalLoginService>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = FakeConnectionString })
            .Build());
        GoogleSignInProfile? capturedProfile = null;
        var createdCustomer = new Customer
        {
            Id = 77,
            Username = "new_google_user",
            Email = "new@example.com"
        };
        externalLoginMock
            .Setup(s => s.FindByLoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Customer?)null);
        externalLoginMock
            .Setup(s => s.CreateLoginAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        externalLoginMock
            .Setup(s => s.CreateGoogleCustomerAsync(It.IsAny<GoogleSignInProfile>(), It.IsAny<CancellationToken>()))
            .Callback<GoogleSignInProfile, CancellationToken>((profile, _) => capturedProfile = profile)
            .ReturnsAsync(createdCustomer);

        var controller = CreateController(
            authenticateResult: SuccessfulGoogleResult(email: " New@Example.COM ", firstName: "New", lastName: "User"),
            externalLoginMock: externalLoginMock,
            authenticationMock: authenticationMock);

        var result = await controller.GoogleCallback(null, CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/tiers"));
        Assert.That(capturedProfile?.Email, Is.EqualTo("new@example.com"));
        authenticationMock.Verify(s => s.SignInAsync(
            It.IsAny<HttpContext>(),
            It.IsAny<string>(),
            It.Is<ClaimsPrincipal>(p => HasClaimValue(p, ClaimTypes.Name, "new_google_user")),
            It.IsAny<AuthenticationProperties?>()), Times.Once);
    }

    [Test]
    public async Task GoogleCallback_WhenCreateThrowsDuplicateEmail_RedirectsToEmailExists()
    {
        var controller = CreateController(
            authenticateResult: SuccessfulGoogleResult(),
            createGoogleThrows: new DuplicateCustomerEmailException("new@example.com"));

        var result = await controller.GoogleCallback(null, CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/login?error=google_email_exists"));
    }

    [Test]
    public async Task GoogleCallback_WhenCreateThrowsUnexpectedException_RedirectsToGoogleAuthFailed()
    {
        var controller = CreateController(
            authenticateResult: SuccessfulGoogleResult(),
            createGoogleThrows: new InvalidOperationException("boom"));

        var result = await controller.GoogleCallback(null, CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/login?error=google_auth_failed"));
    }

    [Test]
    public async Task LinkedInLogin_StartsLinkedInChallenge()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync("/auth/linkedin?returnUrl=%2Fdashboard&source=login");

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.Host, Does.Contain("linkedin"));
        });
    }

    [Test]
    public void LinkedInLogin_WithMissingCredentials_RedirectsToLoginConfigurationError()
    {
        var controller = CreateController(linkedInOptions: new OAuthOptions());

        var result = controller.LinkedInLogin("/dashboard");

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/login?error=linkedin_not_configured&returnUrl=%2Fdashboard"));
    }

    [Test]
    public async Task LinkedInCallback_WithFailedExternalAuthentication_RedirectsToSignupWithError()
    {
        var controller = CreateController(authenticateResult: AuthenticateResult.Fail("no ticket"));

        var result = await controller.LinkedInCallback("/dashboard", CancellationToken.None, AuthController.SignupSource);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/signup?error=linkedin_auth_failed"));
    }

    [Test]
    public async Task LinkedInCallback_WithMissingProviderKey_RedirectsToLoginWithError()
    {
        var controller = CreateController(authenticateResult: SuccessfulLinkedInResult(providerKey: null));

        var result = await controller.LinkedInCallback(null, CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/login?error=linkedin_auth_failed"));
    }

    [Test]
    public async Task LinkedInCallback_WithMissingEmail_RedirectsToLoginWithError()
    {
        var controller = CreateController(authenticateResult: SuccessfulLinkedInResult(email: null));

        var result = await controller.LinkedInCallback(null, CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/login?error=linkedin_auth_failed"));
    }

    [Test]
    public async Task LinkedInCallback_WithExplicitlyUnverifiedEmail_RedirectsToLoginWithError()
    {
        var controller = CreateController(authenticateResult: SuccessfulLinkedInResult(emailVerified: "false"));

        var result = await controller.LinkedInCallback(null, CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/login?error=linkedin_auth_failed"));
    }

    [Test]
    public async Task LinkedInCallback_WithExistingLinkedCustomer_SignsInAndRedirectsToReturnUrl()
    {
        var authenticationMock = new Mock<IAuthenticationService>();
        var linkedCustomer = new Customer
        {
            Id = 52,
            Username = "linked_in",
            Email = "linked@example.com"
        };
        var controller = CreateController(
            authenticateResult: SuccessfulLinkedInResult(email: linkedCustomer.Email),
            linkedExternalCustomer: linkedCustomer,
            authenticationMock: authenticationMock);

        var result = await controller.LinkedInCallback("/interviews/new", CancellationToken.None);

        Assert.That(result, Is.TypeOf<LocalRedirectResult>());
        var redirect = (LocalRedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/interviews/new"));
        authenticationMock.Verify(s => s.SignInAsync(
            It.IsAny<HttpContext>(),
            It.IsAny<string>(),
            It.Is<ClaimsPrincipal>(p => HasClaimValue(p, ClaimTypes.Name, "linked_in")),
            It.IsAny<AuthenticationProperties?>()), Times.Once);
    }

    [Test]
    public async Task LinkedInCallback_WithExistingUnlinkedEmail_RedirectsToLoginWithEmailExists()
    {
        var existingCustomer = new Customer
        {
            Id = 43,
            Username = "passworduser",
            Email = "existing@example.com"
        };
        var controller = CreateController(
            authenticateResult: SuccessfulLinkedInResult(email: " Existing@Example.COM "),
            existingEmailCustomer: existingCustomer);

        var result = await controller.LinkedInCallback("/dashboard", CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/login?error=linkedin_email_exists&returnUrl=%2Fdashboard"));
    }

    [Test]
    public async Task LinkedInCallback_WithNewUser_CreatesCustomerAndExternalLoginAndRedirectsToTiers()
    {
        var authenticationMock = new Mock<IAuthenticationService>();
        var signupMock = new Mock<CustomerSignupService>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = FakeConnectionString })
            .Build());
        var externalLoginMock = new Mock<CustomerExternalLoginService>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = FakeConnectionString })
            .Build());

        var capturedCustomers = new List<Customer>();
        (int customerId, string provider, string providerKey)? createdLogin = null;
        var createAttempt = 0;

        signupMock
            .Setup(s => s.CreateAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()))
            .Callback<Customer, CancellationToken>((customer, _) => capturedCustomers.Add(customer))
            .ReturnsAsync(() =>
            {
                createAttempt++;
                if (createAttempt == 1)
                {
                    throw new DuplicateUsernameException("new_user");
                }

                return 88;
            });

        externalLoginMock
            .Setup(s => s.FindByLoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Customer?)null);
        externalLoginMock
            .Setup(s => s.CreateGoogleCustomerAsync(It.IsAny<GoogleSignInProfile>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("not used"));
        externalLoginMock
            .Setup(s => s.CreateLoginAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<int, string, string, CancellationToken>((customerId, provider, providerKey, _) =>
                createdLogin = (customerId, provider, providerKey))
            .Returns(Task.CompletedTask);

        var controller = CreateController(
            authenticateResult: SuccessfulLinkedInResult(
                providerKey: " linkedin-subject ",
                email: " New.User@Example.COM ",
                firstName: " New ",
                lastName: " User "),
            externalLoginMock: externalLoginMock,
            signupMock: signupMock,
            authenticationMock: authenticationMock);

        var result = await controller.LinkedInCallback(null, CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/tiers"));
        Assert.That(capturedCustomers, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(capturedCustomers[0].Username, Is.EqualTo("new_user"));
            Assert.That(capturedCustomers[1].Username, Is.EqualTo("new_user2"));
            Assert.That(capturedCustomers[1].Email, Is.EqualTo("new.user@example.com"));
            Assert.That(capturedCustomers[1].FirstName, Is.EqualTo("New"));
            Assert.That(capturedCustomers[1].LastName, Is.EqualTo("User"));
            Assert.That(createdLogin, Is.EqualTo((88, CustomerExternalLoginService.LinkedInProvider, " linkedin-subject ")));
        });
        authenticationMock.Verify(s => s.SignInAsync(
            It.IsAny<HttpContext>(),
            It.IsAny<string>(),
            It.Is<ClaimsPrincipal>(p => HasClaimValue(p, ClaimTypes.Name, "new_user2")),
            It.IsAny<AuthenticationProperties?>()), Times.Once);
    }

    [Test]
    public async Task LinkedInCallback_WhenCreateLoginThrows_RedirectsToLinkedInAuthFailed()
    {
        var signupMock = new Mock<CustomerSignupService>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = FakeConnectionString })
            .Build());
        signupMock
            .Setup(s => s.CreateAsync(It.IsAny<Customer>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(88);

        var externalLoginMock = new Mock<CustomerExternalLoginService>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = FakeConnectionString })
            .Build());
        externalLoginMock
            .Setup(s => s.FindByLoginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Customer?)null);
        externalLoginMock
            .Setup(s => s.CreateLoginAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));

        var controller = CreateController(
            authenticateResult: SuccessfulLinkedInResult(),
            externalLoginMock: externalLoginMock,
            signupMock: signupMock);

        var result = await controller.LinkedInCallback(null, CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/login?error=linkedin_auth_failed"));
    }

    [Test]
    public void BuildAuthPageRedirect_ForLoginSource_PreservesSafeReturnUrl()
    {
        var redirect = AuthController.BuildAuthPageRedirect("google_auth_failed", "login", "/dashboard");

        Assert.That(redirect, Is.EqualTo("/login?error=google_auth_failed&returnUrl=%2Fdashboard"));
    }

    [Test]
    public void BuildAuthPageRedirect_ForSignupSource_IgnoresReturnUrl()
    {
        var redirect = AuthController.BuildAuthPageRedirect("linkedin_auth_failed", AuthController.SignupSource, "/dashboard");

        Assert.That(redirect, Is.EqualTo("/signup?error=linkedin_auth_failed"));
    }

    [Test]
    public void BuildAuthPageRedirect_WithUnsafeReturnUrl_DoesNotAppendIt()
    {
        var redirect = AuthController.BuildAuthPageRedirect("google_auth_failed", "login", "//evil.example.com");

        Assert.That(redirect, Is.EqualTo("/login?error=google_auth_failed"));
    }

    [Test]
    public async Task Logout_AlwaysRedirectsToLogin()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory);

        var response = await client.PostAsync("/auth/logout", content: null);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.OriginalString, Is.EqualTo("/login"));
        });
    }
}
