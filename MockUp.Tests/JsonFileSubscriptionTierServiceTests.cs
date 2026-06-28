using Microsoft.AspNetCore.Hosting;
using MockUp.Services;
using MockUp.Tests.Pages;
using Moq;

namespace MockUp.Tests;

[TestFixture]
public class JsonFileSubscriptionTierServiceTests
{
    private static JsonFileSubscriptionTierService CreateService()
    {
        var environment = new Mock<IWebHostEnvironment>();
        environment.Setup(e => e.WebRootPath).Returns(TestFixture.DataWebRootPath);
        return new JsonFileSubscriptionTierService(environment.Object);
    }

    [Test]
    public void Constructor_WithValidEnvironment_DoesNotThrow()
    {
        var environment = new Mock<IWebHostEnvironment>();
        environment.Setup(e => e.WebRootPath).Returns("/tmp/wwwroot");

        Assert.DoesNotThrow(() => new JsonFileSubscriptionTierService(environment.Object));
    }

    [Test]
    public void GetAll_ReturnsAllTiersFromCatalog()
    {
        var service = CreateService();

        var tiers = service.GetAll().ToList();

        // The seeded tiers.json has Free, Limited, Premium.
        Assert.That(tiers, Has.Count.GreaterThanOrEqualTo(3));
    }

    [Test]
    public void GetAll_ReturnsTiersWithExpectedNames()
    {
        var service = CreateService();

        var names = service.GetAll().Select(t => t.Name).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(names, Does.Contain("Free"));
            Assert.That(names, Does.Contain("Limited"));
            Assert.That(names, Does.Contain("Premium"));
        });
    }

    [Test]
    public void GetById_WithExistingId_ReturnsMatchingTier()
    {
        var service = CreateService();
        var firstTier = service.GetAll().First();

        var found = service.GetById(firstTier.Id);

        Assert.That(found, Is.Not.Null);
        Assert.That(found!.Id, Is.EqualTo(firstTier.Id));
        Assert.That(found.Name, Is.EqualTo(firstTier.Name));
    }

    [Test]
    public void GetById_WithUnknownId_ReturnsNull()
    {
        var service = CreateService();

        var found = service.GetById(99999);

        Assert.That(found, Is.Null);
    }
}
