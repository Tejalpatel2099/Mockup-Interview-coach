using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using MockUp.Controllers;
using MockUp.Services;
using Moq;

namespace MockUp.Tests;

[TestFixture]
public class ProgramStartupTests
{
    private static WebApplicationFactory<Program> CreateFactory(
        string environment = "Testing",
        Mock<InterviewRequestService>? interviewRequestMock = null,
        Mock<InterviewPrepResultService>? prepResultMock = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;",
                ["Authentication:Google:ClientId"] = "google-client-id",
                ["Authentication:Google:ClientSecret"] = "google-client-secret",
                ["Authentication:LinkedIn:ClientId"] = "linkedin-client-id",
                ["Authentication:LinkedIn:ClientSecret"] = "linkedin-client-secret"
            })
            .Build();

        interviewRequestMock ??= new Mock<InterviewRequestService>(configuration);
        interviewRequestMock
            .Setup(service => service.EnsureSchemaAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        prepResultMock ??= new Mock<InterviewPrepResultService>(configuration);
        prepResultMock
            .Setup(service => service.EnsureSchemaAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;",
                    ["Authentication:Google:ClientId"] = "google-client-id",
                    ["Authentication:Google:ClientSecret"] = "google-client-secret",
                    ["Authentication:LinkedIn:ClientId"] = "linkedin-client-id",
                    ["Authentication:LinkedIn:ClientSecret"] = "linkedin-client-secret"
                });
            });

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<InterviewRequestService>();
                services.AddScoped(_ => interviewRequestMock.Object);

                services.RemoveAll<InterviewPrepResultService>();
                services.AddScoped(_ => prepResultMock.Object);
            });
        });
    }

    [Test]
    public void Startup_InNonTestingEnvironment_EnsuresSchemasAndConfiguresExternalCookie()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
            })
            .Build();

        var interviewRequestMock = new Mock<InterviewRequestService>(configuration);
        interviewRequestMock
            .Setup(service => service.EnsureSchemaAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var prepResultMock = new Mock<InterviewPrepResultService>(configuration);
        prepResultMock
            .Setup(service => service.EnsureSchemaAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        using var factory = CreateFactory("Production", interviewRequestMock, prepResultMock);
        using var client = factory.CreateClient();
        var externalCookieOptions = factory.Services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get("MockUp.External");

        Assert.Multiple(() =>
        {
            Assert.That(externalCookieOptions.Cookie.Name, Is.EqualTo("MockUp.External"));
            Assert.That(externalCookieOptions.Cookie.HttpOnly, Is.True);
            Assert.That(externalCookieOptions.Cookie.SameSite, Is.EqualTo(SameSiteMode.Lax));
            Assert.That(externalCookieOptions.ExpireTimeSpan, Is.EqualTo(TimeSpan.FromMinutes(5)));
        });

        interviewRequestMock.Verify(service => service.EnsureSchemaAsync(It.IsAny<CancellationToken>()), Times.Once);
        prepResultMock.Verify(service => service.EnsureSchemaAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Startup_GoogleRemoteFailure_OnCancellation_RedirectsBackToLogin()
    {
        using var factory = CreateFactory();
        var googleOptions = factory.Services
            .GetRequiredService<IOptionsMonitor<GoogleOptions>>()
            .Get(GoogleDefaults.AuthenticationScheme);

        var httpContext = new DefaultHttpContext
        {
            RequestServices = factory.Services
        };
        httpContext.Request.QueryString = new QueryString("?error=access_denied");

        var properties = new AuthenticationProperties();
        properties.Items[AuthController.AuthSourceItemKey] = "login";
        properties.Items[AuthController.ReturnUrlItemKey] = "/dashboard";

        var context = new RemoteFailureContext(
            httpContext,
            new AuthenticationScheme(GoogleDefaults.AuthenticationScheme, null, typeof(GoogleHandler)),
            googleOptions,
            new Exception("Access was denied by the resource owner or by the remote server."))
        {
            Properties = properties
        };

        await googleOptions.Events.OnRemoteFailure(context);

        Assert.That(httpContext.Response.Headers.Location.ToString(), Is.EqualTo("/login?error=google_auth_cancelled&returnUrl=%2Fdashboard"));
    }

    [Test]
    public async Task Startup_LinkedInRemoteFailure_OnCancellation_RedirectsBackToSignup()
    {
        using var factory = CreateFactory();
        var linkedInOptions = factory.Services
            .GetRequiredService<IOptionsMonitor<OAuthOptions>>()
            .Get("LinkedIn");

        var httpContext = new DefaultHttpContext
        {
            RequestServices = factory.Services
        };

        var properties = new AuthenticationProperties();
        properties.Items[AuthController.AuthSourceItemKey] = AuthController.SignupSource;

        var context = new RemoteFailureContext(
            httpContext,
            new AuthenticationScheme("LinkedIn", null, typeof(OAuthHandler<OAuthOptions>)),
            linkedInOptions,
            new Exception("user_cancelled_authorize;Description=The user cancelled the authorization"))
        {
            Properties = properties
        };

        await linkedInOptions.Events.OnRemoteFailure(context);

        Assert.That(httpContext.Response.Headers.Location.ToString(), Is.EqualTo("/signup?error=linkedin_auth_cancelled"));
    }
}
