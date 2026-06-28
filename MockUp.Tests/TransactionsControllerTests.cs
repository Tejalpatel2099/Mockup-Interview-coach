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
public class TransactionsControllerTests
{
    private const int TestCustomerId = 42;

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static Mock<TransactionDirectoryService> TxMock(IReadOnlyList<Transaction>? transactions = null)
    {
        var mock = new Mock<TransactionDirectoryService>(StubConfig());
        mock.Setup(s => s.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(transactions ?? Array.Empty<Transaction>());
        return mock;
    }

    private static Mock<ServiceOrProductRepository> SvcMock(IReadOnlyList<ServiceOrProduct>? services = null)
    {
        var mock = new Mock<ServiceOrProductRepository>(StubConfig());
        mock.Setup(s => s.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(services ?? Array.Empty<ServiceOrProduct>());
        return mock;
    }

    private static TransactionsController CreateController(
        Mock<TransactionDirectoryService> txMock,
        Mock<ServiceOrProductRepository> svcMock,
        int claimId)
    {
        var controller = new TransactionsController(txMock.Object, svcMock.Object);
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, claimId.ToString()) };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };
        return controller;
    }

    private static List<TransactionSummary> OkList(IActionResult result)
    {
        var ok = (OkObjectResult)result;
        return ((IEnumerable<TransactionSummary>)ok.Value!).ToList();
    }

    [Test]
    public void Constructor_WithValidDependencies_DoesNotThrow()
    {
        Assert.DoesNotThrow(() => new TransactionsController(TxMock().Object, SvcMock().Object));
    }

    [Test]
    public async Task GetMy_WithNoTransactions_ReturnsOkEmptyList()
    {
        var controller = CreateController(TxMock(), SvcMock(), TestCustomerId);

        var result = await controller.GetMy(CancellationToken.None);

        Assert.That(result, Is.InstanceOf<OkObjectResult>());
        Assert.That(OkList(result), Is.Empty);
    }

    [Test]
    public async Task GetMy_FiltersByCurrentCustomerOnly()
    {
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = TestCustomerId, ServiceOrProductId = 1, ValueAtTime = 4.99m, TierAtTime = "Free", TransactionDate = DateTime.UtcNow },
            new() { Id = 2, CustomerId = 999, ServiceOrProductId = 2, ValueAtTime = 9.99m, TierAtTime = "Premium", TransactionDate = DateTime.UtcNow }
        };
        var controller = CreateController(TxMock(transactions), SvcMock(), TestCustomerId);

        var list = OkList(await controller.GetMy(CancellationToken.None));

        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].Id, Is.EqualTo(1));
    }

    [Test]
    public async Task GetMy_IncludesResolvedServiceName()
    {
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = TestCustomerId, ServiceOrProductId = 7, ValueAtTime = 4.99m, TierAtTime = "Free", TransactionDate = DateTime.UtcNow }
        };
        var services = new List<ServiceOrProduct> { new() { Id = 7, Name = "Job Listing Analysis" } };
        var controller = CreateController(TxMock(transactions), SvcMock(services), TestCustomerId);

        var list = OkList(await controller.GetMy(CancellationToken.None));

        Assert.That(list[0].ServiceName, Is.EqualTo("Job Listing Analysis"));
    }

    [Test]
    public async Task GetMy_WithUnknownService_FallsBackToPlaceholder()
    {
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = TestCustomerId, ServiceOrProductId = 99, ValueAtTime = 4.99m, TierAtTime = "Free", TransactionDate = DateTime.UtcNow }
        };
        var controller = CreateController(TxMock(transactions), SvcMock(), TestCustomerId);

        var list = OkList(await controller.GetMy(CancellationToken.None));

        Assert.That(list[0].ServiceName, Does.Contain("99"));
    }

    [Test]
    public async Task GetMy_ReturnsSortedByTransactionDateDescending()
    {
        var older = DateTime.UtcNow.AddDays(-5);
        var newer = DateTime.UtcNow;
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = TestCustomerId, ServiceOrProductId = 1, TransactionDate = older, ValueAtTime = 4.99m, TierAtTime = "Free" },
            new() { Id = 2, CustomerId = TestCustomerId, ServiceOrProductId = 1, TransactionDate = newer, ValueAtTime = 4.99m, TierAtTime = "Free" }
        };
        var controller = CreateController(TxMock(transactions), SvcMock(), TestCustomerId);

        var list = OkList(await controller.GetMy(CancellationToken.None));

        Assert.That(list[0].TransactionDate, Is.EqualTo(newer));
        Assert.That(list[1].TransactionDate, Is.EqualTo(older));
    }

    [Test]
    public async Task GetMy_ResponseIncludesAllRequiredFields()
    {
        var date = new DateTime(2026, 3, 15, 0, 0, 0, DateTimeKind.Utc);
        var transactions = new List<Transaction>
        {
            new() { Id = 5, CustomerId = TestCustomerId, ServiceOrProductId = 3, ValueAtTime = 14.99m, TierAtTime = "Premium", TransactionDate = date }
        };
        var services = new List<ServiceOrProduct> { new() { Id = 3, Name = "Voice Mock Interview" } };
        var controller = CreateController(TxMock(transactions), SvcMock(services), TestCustomerId);

        var list = OkList(await controller.GetMy(CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(list[0].Id, Is.EqualTo(5));
            Assert.That(list[0].ServiceName, Is.EqualTo("Voice Mock Interview"));
            Assert.That(list[0].ValueAtTime, Is.EqualTo(14.99m));
            Assert.That(list[0].TierAtTime, Is.EqualTo("Premium"));
            Assert.That(list[0].TransactionDate, Is.EqualTo(date));
        });
    }

    [Test]
    public async Task GetMy_WithMissingIdentifierClaim_ReturnsUnauthorized()
    {
        var controller = new TransactionsController(TxMock().Object, SvcMock().Object);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal() }
        };

        var result = await controller.GetMy(CancellationToken.None);

        Assert.That(result, Is.InstanceOf<UnauthorizedResult>());
    }

    [Test]
    public async Task GetMy_NeverExposeOtherCustomersTransactions()
    {
        var transactions = new List<Transaction>
        {
            new() { Id = 1, CustomerId = 1, ServiceOrProductId = 1, ValueAtTime = 4.99m, TierAtTime = "Free", TransactionDate = DateTime.UtcNow },
            new() { Id = 2, CustomerId = 2, ServiceOrProductId = 1, ValueAtTime = 4.99m, TierAtTime = "Free", TransactionDate = DateTime.UtcNow },
            new() { Id = 3, CustomerId = TestCustomerId, ServiceOrProductId = 1, ValueAtTime = 4.99m, TierAtTime = "Free", TransactionDate = DateTime.UtcNow }
        };
        var controller = CreateController(TxMock(transactions), SvcMock(), TestCustomerId);

        var list = OkList(await controller.GetMy(CancellationToken.None));

        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].Id, Is.EqualTo(3));
    }
}
