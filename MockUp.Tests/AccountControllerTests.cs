using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MockUp.Controllers;
using MockUp.Services;
using Moq;

namespace MockUp.Tests;

[TestFixture]
public class AccountControllerTests
{
    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static AccountController CreateController(
        Mock<CustomerProfileService> profileMock,
        Mock<IAuthenticationService> authMock,
        string? claimValue = "42")
    {
        var services = new ServiceCollection()
            .AddSingleton(authMock.Object)
            .BuildServiceProvider();

        var claims = new List<Claim>
        {
            new(ClaimTypes.Role, CustomerAuthenticationService.CustomerRole)
        };

        if (claimValue is not null)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, claimValue));
        }

        var httpContext = new DefaultHttpContext
        {
            RequestServices = services,
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"))
        };

        var actionContext = new ActionContext(httpContext, new RouteData(), new ControllerActionDescriptor());
        return new AccountController(profileMock.Object)
        {
            ControllerContext = new ControllerContext(actionContext)
        };
    }

    [Test]
    public async Task Delete_WhenServiceDeletesCustomer_SignsOutAndRedirectsToLogin()
    {
        var profileMock = new Mock<CustomerProfileService>(StubConfig());
        profileMock.Setup(s => s.DeleteAsync(42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var authMock = new Mock<IAuthenticationService>();
        authMock.Setup(s => s.SignOutAsync(
                It.IsAny<HttpContext>(),
                It.IsAny<string>(),
                It.IsAny<AuthenticationProperties?>()))
            .Returns(Task.CompletedTask);
        var controller = CreateController(profileMock, authMock);

        var result = await controller.Delete(CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/login?deleted=1"));
        authMock.Verify(s => s.SignOutAsync(
            It.IsAny<HttpContext>(),
            "Cookies",
            It.IsAny<AuthenticationProperties?>()), Times.Once);
    }

    [Test]
    public async Task Delete_WhenServiceReturnsFalse_DoesNotSignOutAndRedirectsBack()
    {
        var profileMock = new Mock<CustomerProfileService>(StubConfig());
        profileMock.Setup(s => s.DeleteAsync(42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var authMock = new Mock<IAuthenticationService>();
        var controller = CreateController(profileMock, authMock);

        var result = await controller.Delete(CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/profile/edit?error=delete_failed"));
        authMock.Verify(s => s.SignOutAsync(
            It.IsAny<HttpContext>(),
            It.IsAny<string>(),
            It.IsAny<AuthenticationProperties?>()), Times.Never);
    }

    [Test]
    public async Task Delete_WithMissingCustomerClaim_DoesNotCallService()
    {
        var profileMock = new Mock<CustomerProfileService>(StubConfig());
        var authMock = new Mock<IAuthenticationService>();
        var controller = CreateController(profileMock, authMock, claimValue: null);

        var result = await controller.Delete(CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/profile/edit?error=delete_failed"));
        profileMock.Verify(s => s.DeleteAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Delete_WithInvalidCustomerClaim_DoesNotCallService()
    {
        var profileMock = new Mock<CustomerProfileService>(StubConfig());
        var authMock = new Mock<IAuthenticationService>();
        var controller = CreateController(profileMock, authMock, claimValue: "not-an-int");

        var result = await controller.Delete(CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/profile/edit?error=delete_failed"));
        profileMock.Verify(s => s.DeleteAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Delete_WhenServiceThrows_DoesNotSignOutAndRedirectsBack()
    {
        var profileMock = new Mock<CustomerProfileService>(StubConfig());
        profileMock.Setup(s => s.DeleteAsync(42, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));
        var authMock = new Mock<IAuthenticationService>();
        var controller = CreateController(profileMock, authMock);

        var result = await controller.Delete(CancellationToken.None);

        Assert.That(result, Is.TypeOf<RedirectResult>());
        var redirect = (RedirectResult)result;
        Assert.That(redirect.Url, Is.EqualTo("/profile/edit?error=delete_failed"));
        authMock.Verify(s => s.SignOutAsync(
            It.IsAny<HttpContext>(),
            It.IsAny<string>(),
            It.IsAny<AuthenticationProperties?>()), Times.Never);
    }
}
