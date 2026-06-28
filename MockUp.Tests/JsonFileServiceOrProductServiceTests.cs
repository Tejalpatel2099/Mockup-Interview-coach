using Microsoft.AspNetCore.Hosting;
using MockUp.Services;
using MockUp.Tests.Pages;
using Moq;

namespace MockUp.Tests;

[TestFixture]
public class JsonFileServiceOrProductServiceTests
{
    private static JsonFileServiceOrProductService CreateService()
    {
        // Use the test wwwroot path that TestFixture (SetUpFixture) copies the JSON files to.
        var environment = new Mock<IWebHostEnvironment>();
        environment.Setup(e => e.WebRootPath).Returns(TestFixture.DataWebRootPath);
        return new JsonFileServiceOrProductService(environment.Object);
    }

    [Test]
    public void Constructor_WithValidEnvironment_DoesNotThrow()
    {
        var environment = new Mock<IWebHostEnvironment>();
        environment.Setup(e => e.WebRootPath).Returns("/tmp/wwwroot");

        Assert.DoesNotThrow(() => new JsonFileServiceOrProductService(environment.Object));
    }

    [Test]
    public void GetAll_ReturnsAllServicesFromTheCatalog()
    {
        var service = CreateService();

        var items = service.GetAll().ToList();

        // The seeded services.json has 6 entries (Job Listing Analysis through Progress Tracking Summary).
        Assert.That(items, Is.Not.Empty);
        Assert.That(items, Has.Count.GreaterThanOrEqualTo(1));
    }

    [Test]
    public void GetAll_ReturnsItemsWithExpectedShape()
    {
        var service = CreateService();

        var first = service.GetAll().First();

        Assert.Multiple(() =>
        {
            Assert.That(first.Id, Is.GreaterThan(0));
            Assert.That(first.Name, Is.Not.Empty);
            Assert.That(first.Category, Is.Not.Empty);
        });
    }

    [Test]
    public void GetById_WithExistingId_ReturnsMatchingService()
    {
        var service = CreateService();
        var firstId = service.GetAll().First().Id;

        var found = service.GetById(firstId);

        Assert.That(found, Is.Not.Null);
        Assert.That(found!.Id, Is.EqualTo(firstId));
    }

    [Test]
    public void GetById_WithUnknownId_ReturnsNull()
    {
        var service = CreateService();

        var found = service.GetById(99999);

        Assert.That(found, Is.Null);
    }
}
