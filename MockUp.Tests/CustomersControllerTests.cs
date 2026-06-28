using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using MockUp.Controllers;
using MockUp.Models;
using MockUp.Services;
using Moq;

namespace MockUp.Tests;

[TestFixture]
public class CustomersControllerTests
{
    private const int TestCustomerId = 42;

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static Mock<CustomerProfileService> CreateServiceMock(bool updateReturns = true)
    {
        var mock = new Mock<CustomerProfileService>(StubConfig());
        mock.Setup(s => s.UpdateProfileAsync(
                It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(updateReturns);
        return mock;
    }

    private static CustomersController CreateController(Mock<CustomerProfileService> serviceMock, int claimId)
    {
        var controller = new CustomersController(serviceMock.Object);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, claimId.ToString())
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };
        return controller;
    }

    private static UpdateProfileRequest ValidRequest() => new()
    {
        FirstName = "Alice",
        LastName = "Smith",
        Email = "alice@example.com"
    };

    [Test]
    public void Constructor_WithValidService_DoesNotThrow()
    {
        var serviceMock = CreateServiceMock();
        Assert.DoesNotThrow(() => new CustomersController(serviceMock.Object));
    }

    [Test]
    public async Task UpdateProfile_WithValidRequest_ReturnsOk()
    {
        var serviceMock = CreateServiceMock(updateReturns: true);
        var controller = CreateController(serviceMock, TestCustomerId);

        var result = await controller.UpdateProfile(TestCustomerId, ValidRequest(), CancellationToken.None);

        Assert.That(result, Is.InstanceOf<OkObjectResult>());
    }

    [Test]
    public async Task UpdateProfile_WithValidRequest_CallsServiceWithCorrectArguments()
    {
        var serviceMock = CreateServiceMock(updateReturns: true);
        var controller = CreateController(serviceMock, TestCustomerId);
        var request = ValidRequest();

        await controller.UpdateProfile(TestCustomerId, request, CancellationToken.None);

        serviceMock.Verify(s => s.UpdateProfileAsync(
            TestCustomerId,
            request.FirstName,
            request.LastName,
            request.Email,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task UpdateProfile_WhenServiceReturnsFalse_ReturnsBadRequest()
    {
        var serviceMock = CreateServiceMock(updateReturns: false);
        var controller = CreateController(serviceMock, TestCustomerId);

        var result = await controller.UpdateProfile(TestCustomerId, ValidRequest(), CancellationToken.None);

        Assert.That(result, Is.InstanceOf<BadRequestObjectResult>());
    }

    [Test]
    public async Task UpdateProfile_WithMismatchedUserId_ReturnsForbid()
    {
        var serviceMock = CreateServiceMock();
        var controller = CreateController(serviceMock, claimId: 99);

        var result = await controller.UpdateProfile(TestCustomerId, ValidRequest(), CancellationToken.None);

        Assert.That(result, Is.InstanceOf<ForbidResult>());
    }

    [Test]
    public async Task UpdateProfile_WithMismatchedUserId_DoesNotCallService()
    {
        var serviceMock = CreateServiceMock();
        var controller = CreateController(serviceMock, claimId: 99);

        await controller.UpdateProfile(TestCustomerId, ValidRequest(), CancellationToken.None);

        serviceMock.Verify(s => s.UpdateProfileAsync(
            It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task UpdateProfile_WithInvalidModelState_ReturnsBadRequest()
    {
        var serviceMock = CreateServiceMock();
        var controller = CreateController(serviceMock, TestCustomerId);
        controller.ModelState.AddModelError("Email", "A valid email address is required");

        var result = await controller.UpdateProfile(TestCustomerId, ValidRequest(), CancellationToken.None);

        Assert.That(result, Is.InstanceOf<BadRequestObjectResult>());
    }

    [Test]
    public async Task UpdateProfile_WithInvalidModelState_DoesNotCallService()
    {
        var serviceMock = CreateServiceMock();
        var controller = CreateController(serviceMock, TestCustomerId);
        controller.ModelState.AddModelError("FirstName", "First name is required");

        await controller.UpdateProfile(TestCustomerId, ValidRequest(), CancellationToken.None);

        serviceMock.Verify(s => s.UpdateProfileAsync(
            It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task UpdateProfile_WithInvalidModelState_IncludesErrorsInResponse()
    {
        var serviceMock = CreateServiceMock();
        var controller = CreateController(serviceMock, TestCustomerId);
        controller.ModelState.AddModelError("Email", "A valid email address is required");

        var result = await controller.UpdateProfile(TestCustomerId, ValidRequest(), CancellationToken.None);

        var bad = (BadRequestObjectResult)result;
        var errorsProperty = bad.Value!.GetType().GetProperty("errors")!;
        var errors = errorsProperty.GetValue(bad.Value) as IEnumerable<string>;
        Assert.That(errors, Is.Not.Null.And.Not.Empty);
    }
}
