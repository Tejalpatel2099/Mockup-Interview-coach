using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using MockUp.Controllers;
using MockUp.Models;
using MockUp.Services;
using Moq;

namespace MockUp.Tests;

[TestFixture]
public class ServicesControllerTests
{
    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static Mock<ServiceOrProductRepository> CreateRepositoryMock()
        => new(StubConfig());

    [Test]
    public void Constructor_WithValidRepository_DoesNotThrow()
    {
        var repositoryMock = CreateRepositoryMock();

        Assert.DoesNotThrow(() => new ServicesController(repositoryMock.Object));
    }

    [Test]
    public async Task Get_ReturnsOkWithOnlyActiveItems()
    {
        var items = new List<ServiceOrProduct>
        {
            new() { Id = 1, Name = "Job Listing Analysis", Category = "Analysis", Value = 4.99m, IsAvailable = true },
            new() { Id = 2, Name = "Voice Mock Interview", Category = "Practice", Value = 14.99m, IsAvailable = false, IsPremiumOnly = true }
        };

        var repositoryMock = CreateRepositoryMock();
        repositoryMock.Setup(repo => repo.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(items);
        var controller = new ServicesController(repositoryMock.Object);

        var result = await controller.Get(CancellationToken.None);

        Assert.That(result, Is.InstanceOf<OkObjectResult>());
        var ok = (OkObjectResult)result;
        var returned = ok.Value as IEnumerable<ServiceOrProduct>;
        Assert.That(returned, Is.Not.Null);
        var returnedList = returned!.ToList();
        Assert.That(returnedList, Has.Count.EqualTo(1));
        Assert.That(returnedList[0].Id, Is.EqualTo(1));
    }

    [Test]
    public async Task Get_WithExistingId_ReturnsOkWithMatchingItem()
    {
        var item = new ServiceOrProduct { Id = 7, Name = "Feedback Report", Value = 9.99m, IsAvailable = true };
        var repositoryMock = CreateRepositoryMock();
        repositoryMock.Setup(repo => repo.GetByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(item);
        var controller = new ServicesController(repositoryMock.Object);

        var result = await controller.Get(7, CancellationToken.None);

        Assert.That(result, Is.InstanceOf<OkObjectResult>());
        var ok = (OkObjectResult)result;
        Assert.That(ok.Value, Is.SameAs(item));
    }

    [Test]
    public async Task Get_WithUnknownId_ReturnsNotFound()
    {
        var repositoryMock = CreateRepositoryMock();
        repositoryMock.Setup(repo => repo.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ServiceOrProduct?)null);
        var controller = new ServicesController(repositoryMock.Object);

        var result = await controller.Get(99999, CancellationToken.None);

        Assert.That(result, Is.InstanceOf<NotFoundResult>());
    }

    [Test]
    public async Task Get_WithInactiveItem_ReturnsNotFound()
    {
        var item = new ServiceOrProduct { Id = 7, Name = "Feedback Report", Value = 9.99m, IsAvailable = false };
        var repositoryMock = CreateRepositoryMock();
        repositoryMock.Setup(repo => repo.GetByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(item);
        var controller = new ServicesController(repositoryMock.Object);

        var result = await controller.Get(7, CancellationToken.None);

        Assert.That(result, Is.InstanceOf<NotFoundResult>());
    }
}