using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;

namespace MockUp.Tests;

[TestFixture]
public class InterviewServiceArgumentTests
{
    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    [Test]
    public void CreateAsync_NullRequest_ThrowsArgumentNullException()
    {
        var service = new InterviewRequestService(StubConfig());

        Assert.ThrowsAsync<ArgumentNullException>(async () => await service.CreateAsync(null!));
    }

    [Test]
    public void SaveAsync_NullResult_ThrowsArgumentNullException()
    {
        var service = new InterviewPrepResultService(StubConfig());

        Assert.ThrowsAsync<ArgumentNullException>(async () => await service.SaveAsync(null!));
    }

    [Test]
    public async Task GetRecentForCustomer_LimitZero_ReturnsEmptyList()
    {
        var service = new InterviewRequestService(StubConfig());

        var result = await service.GetRecentForCustomerAsync(customerId: 1, limit: 0);

        Assert.That(result, Is.Empty);
    }

    [Test]
    public async Task GetRecentForCustomer_NegativeLimit_ReturnsEmptyList()
    {
        var service = new InterviewRequestService(StubConfig());

        var result = await service.GetRecentForCustomerAsync(customerId: 1, limit: -5);

        Assert.That(result, Is.Empty);
    }
}
