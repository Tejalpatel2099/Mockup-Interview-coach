using System.Security.Claims;

using Bunit;

using Bunit.TestDoubles;

using Microsoft.Extensions.Configuration;

using Microsoft.Extensions.DependencyInjection;

using MockUp.Components.Pages;

using MockUp.Models;

using MockUp.Services;

using Moq;

using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]

public class ProfileTests

{

    private const int TestCustomerId = 42;

    private const string TestUsername = "alice";

    private static IConfiguration StubConfig() => new ConfigurationBuilder()

        .AddInMemoryCollection(new Dictionary<string, string?>

        {

            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"

        })

        .Build();

    private static Customer SeedCustomer() => new()

    {

        Id = TestCustomerId,

        Username = TestUsername,

        Email = "alice@example.com",

        FirstName = "Alice",

        LastName = "Anders",

        TierId = 2,

        CreatedAt = new DateTime(2026, 1, 15),

        UpdatedAt = DateTime.UtcNow

    };

    private static TestContextNUnit CreateContext(Customer? loadedCustomer = null)

    {

        var ctx = new TestContextNUnit();

        // Mock CustomerProfileService

        var profileMock = new Mock<CustomerProfileService>(StubConfig());

        profileMock.Setup(p => p.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync(loadedCustomer ?? SeedCustomer());

        ctx.Services.AddSingleton(profileMock.Object);

        // Mock MySqlSubscriptionTierService

        var tierMock = new Mock<MySqlSubscriptionTierService>(StubConfig());

        tierMock.Setup(t => t.GetByIdAsync(1, It.IsAny<CancellationToken>()))

            .ReturnsAsync(new SubscriptionTier { Id = 1, Name = "Free" });

        tierMock.Setup(t => t.GetByIdAsync(2, It.IsAny<CancellationToken>()))

            .ReturnsAsync(new SubscriptionTier { Id = 2, Name = "Limited" });

        tierMock.Setup(t => t.GetByIdAsync(3, It.IsAny<CancellationToken>()))

            .ReturnsAsync(new SubscriptionTier { Id = 3, Name = "Premium" });

        ctx.Services.AddSingleton(tierMock.Object);

        // Set up authorization

        var authContext = ctx.AddAuthorization();

        authContext.SetAuthorized(TestUsername, AuthorizationState.Authorized);

        authContext.SetClaims(new Claim(ClaimTypes.NameIdentifier, TestCustomerId.ToString()));

        return ctx;

    }

    [Test]

    public void Render_DisplaysPageTitle()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            Assert.That(cut.Markup, Does.Contain("Your Profile"));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_DisplaysCustomerUsername()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            Assert.That(cut.Markup, Does.Contain(TestUsername));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_DisplaysCustomerEmail()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            Assert.That(cut.Markup, Does.Contain("alice@example.com"));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_DisplaysCustomerFirstName()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            Assert.That(cut.Markup, Does.Contain("Alice"));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_DisplaysCustomerLastName()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            Assert.That(cut.Markup, Does.Contain("Anders"));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_DisplaysTierName()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            Assert.That(cut.Markup, Does.Contain("Limited"));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_DisplaysCreatedDate()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            Assert.That(cut.Markup, Does.Contain("January 15, 2026"));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_ChangePlanButton_LinksToTiers()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            var changePlanLink = cut.Find(".btn-save");

            Assert.That(changePlanLink.GetAttribute("href"), Is.EqualTo("/profile/tiers"));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_ChangePlanButton_HasCorrectText()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            var changePlanLink = cut.Find(".btn-save");

            Assert.That(changePlanLink.TextContent.Trim(), Does.Contain("Change Plan"));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_EditProfileButton_Exists()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            var editBtn = cut.Find(".btn-cancel");

            Assert.That(editBtn.TextContent.Trim(), Does.Contain("Edit Profile"));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_EditProfileButton_NavigatesToEditPage()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForState(() => cut.FindAll(".btn-cancel").Any(), TimeSpan.FromSeconds(2));

        cut.Find(".btn-cancel").Click();

        var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();

        Assert.That(nav.Uri, Does.Contain("/profile/edit"));

    }

    [Test]

    public void Render_ShowsCustomerAccountEyebrow()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            Assert.That(cut.Markup, Does.Contain("Customer account"));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_ShowsDetailCards()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            var cards = cut.FindAll(".detail-card");

            Assert.That(cards, Has.Count.EqualTo(6));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_SidebarProfileLinkIsActive()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            var activeLink = cut.Find(".sidebar-link.active");

            Assert.That(activeLink.GetAttribute("href"), Is.EqualTo("/profile"));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_WhenCustomerNotFound_ShowsErrorMessage()

    {

        using var ctx = new TestContextNUnit();

        var profileMock = new Mock<CustomerProfileService>(StubConfig());

        profileMock.Setup(p => p.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))

            .ReturnsAsync((Customer?)null);

        ctx.Services.AddSingleton(profileMock.Object);

        var tierMock = new Mock<MySqlSubscriptionTierService>(StubConfig());

        ctx.Services.AddSingleton(tierMock.Object);

        var authContext = ctx.AddAuthorization();

        authContext.SetAuthorized(TestUsername, AuthorizationState.Authorized);

        authContext.SetClaims(new Claim(ClaimTypes.NameIdentifier, TestCustomerId.ToString()));

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            Assert.That(cut.Markup, Does.Contain("Customer profile not found"));

        }, timeout: TimeSpan.FromSeconds(2));

    }

    [Test]

    public void Render_DisplaysFullName()

    {

        using var ctx = CreateContext();

        var cut = ctx.Render<Profile>();

        cut.WaitForAssertion(() =>

        {

            Assert.That(cut.Markup, Does.Contain("Alice Anders"));

        }, timeout: TimeSpan.FromSeconds(2));

    }

}
