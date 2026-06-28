using Bunit;
using MockUp.Components.Pages;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]
public class HomeTests
{
    /// <summary>
    /// Verifies the Home page renders without throwing any exceptions.
    /// </summary>
    [Test]
    public void Render_DoesNotThrow()
    {
        
        using var ctx = new TestContextNUnit();
        Assert.DoesNotThrow(() => ctx.Render<Home>());
    }

    /// <summary>
    /// Verifies the MockUp brand name appears somewhere on landing page.
    /// </summary>
    [Test]
    public void Render_ShowsBrandName()
    {
        //Arrange
        using var ctx = new TestContextNUnit();
        //Act 
        var cut = ctx.Render<Home>();
        //Assert
        Assert.That(cut.Markup, Does.Contain("MockUp"));
    }

    /// <summary>
    /// Verifies the heo badge displays the correct voice.
    /// </summary>
    [Test]
    public void Render_ShowsHeroBadge()
    {
        // Arrange
        using var ctx = new TestContextNUnit();
        // Act
        var cut = ctx.Render<Home>();
        // Assert
        Assert.That(cut.Markup, Does.Contain("A small practice tool, for students"));
    }

    /// <summary>
    /// Verifies the navbar contains login and signup links and their button labels.
    /// </summary>
    [Test]
    public void Render_ShowsCallsToAction()
    {
        // Arrange
        using var ctx = new TestContextNUnit();
        // Act
        var cut = ctx.Render<Home>();
        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("href=\"/login\""));
            Assert.That(cut.Markup, Does.Contain("href=\"/signup\""));
            Assert.That(cut.Markup, Does.Contain("Get Started"));
            Assert.That(cut.Markup, Does.Contain("Log in"));
        });
    }

    /// <summary>
    /// Verifies the feature cards section renders at least 4 cards describing key features of the product.
    /// </summary>
    [Test]
    public void Render_ShowsFeatureCards()
    {
        //Arrange
        using var ctx = new TestContextNUnit();
        //Act
        var cut = ctx.Render<Home>();
        //Assert
        Assert.That(cut.FindAll(".feature-card"), Has.Count.GreaterThanOrEqualTo(4));
    }
    /// <summary>
    /// Verifies thje hero wrapper section renders with the correct headline, stats, and primary call to action button.
    /// </summary>
    [Test]

    public void Render_ShowsHeroSection()

    {
        //Arrange
        using var ctx = new TestContextNUnit();
        //Act   
        var cut = ctx.Render<Home>();
        //Assert
        Assert.That(cut.FindAll(".lp-hero-wrapper"), Has.Count.EqualTo(1));

    }

    [Test]
    public void Render_HeroSection_ShowsHeadline()

    {
        //Arrange
        using var ctx = new TestContextNUnit();

        var cut = ctx.Render<Home>();

        Assert.That(cut.Markup, Does.Contain("A calm corner of the internet to rehearse the interview."));

    }
    
    /// <summary>
    /// verifies the stats row renders with at least 3 stat numbers.
    /// </summary>
    [Test]

    public void Render_HeroSection_ShowsStatsRow()

    {
        //Arrange
        using var ctx = new TestContextNUnit();
        //Act
        var cut = ctx.Render<Home>();
        //Assert
        Assert.That(cut.FindAll(".hero-stat-number"), Has.Count.GreaterThanOrEqualTo(3));

    }

    /// <summary>
    /// Verifies the hero primary CTA button is present and labeled to invite a new session.
    /// </summary>
    [Test]

    public void Render_HeroSection_ShowsPrimaryCtaButton()

    {
        //Arrange
        using var ctx = new TestContextNUnit();
        //Act
        var cut = ctx.Render<Home>();
        //Assert
        Assert.That(cut.Markup, Does.Contain("Begin a session"));

    }

    /// <summary>
    /// Verifies themarquee section renders on landing page.
    /// </summary>
    [Test]

    public void Render_ShowsMarqueeSection()

    {
        //Arrange
        using var ctx = new TestContextNUnit();
        //Act
        var cut = ctx.Render<Home>();
        //Assert
        Assert.That(cut.FindAll(".marquee-section"), Has.Count.EqualTo(1));

    }

    /// <summary>
    /// Verifies the marquee heading mentions trusted job seekers.
    /// </summary>
    [Test]

    public void Render_MarqueeSection_ShowsHeading()

    {
        //Arrange
        using var ctx = new TestContextNUnit();
        //Act
        var cut = ctx.Render<Home>();
        //Assert
        Assert.That(cut.Markup, Does.Contain("Trusted by job seekers"));

    }

    /// <summary>
    /// Verifies the scrolling marquee track element renders.
    /// </summary>
    [Test]

    public void Render_MarqueeSection_ShowsScrollingTrack()

    {
        //Arrange
        using var ctx = new TestContextNUnit();
        //Act
        var cut = ctx.Render<Home>();
        //Assert
        Assert.That(cut.FindAll(".marquee-track"), Has.Count.EqualTo(1));

    }

    /// <summary>
    /// Verifies well known company names appear in the marquee track to demonstrate social proof.
    /// </summary>
    [Test]

    public void Render_MarqueeSection_ShowsCompanyNames()

    {
        // Arrange
        using var ctx = new TestContextNUnit();
        // Act
        var cut = ctx.Render<Home>();
        // Assert
        Assert.Multiple(() =>

        {

            Assert.That(cut.Markup, Does.Contain("Google"));

            Assert.That(cut.Markup, Does.Contain("Microsoft"));

            Assert.That(cut.Markup, Does.Contain("amazon"));

        });

    }

    /// <summary>
    /// Verifies the how it works section renders on landing page.
    /// </summary>
    [Test]

    public void Render_ShowsHowItWorksSection()

    {
        //Arrange
        using var ctx = new TestContextNUnit();
        //Act
        var cut = ctx.Render<Home>();
        //Assert
        Assert.That(cut.FindAll(".section-how"), Has.Count.EqualTo(1));

    }

    /// <summary>
    /// Verifies exactly 3 step cards in how it works section.
    /// </summary>
    [Test]

    public void Render_HowItWorksSection_ShowsThreeStepCards()

    {
        // Arrange
        using var ctx = new TestContextNUnit();
        // Act
        var cut = ctx.Render<Home>();
        // Assert
        Assert.That(cut.FindAll(".step-card"), Has.Count.EqualTo(3));

    }

    /// <summary>
    /// Verifies step numbers 1,2,3 are visible in correct order.
    /// </summary>
    [Test]

    public void Render_HowItWorksSection_ShowsStepNumbers()

    {
        //Arrange
        using var ctx = new TestContextNUnit();
        //Act
        var cut = ctx.Render<Home>();

        var stepNumbers = cut.FindAll(".step-number");
        //Assert
        Assert.Multiple(() =>

        {

            Assert.That(stepNumbers, Has.Count.EqualTo(3));

            Assert.That(stepNumbers[0].TextContent.Trim(), Is.EqualTo("1"));

            Assert.That(stepNumbers[1].TextContent.Trim(), Is.EqualTo("2"));

            Assert.That(stepNumbers[2].TextContent.Trim(), Is.EqualTo("3"));

        });

    }

    /// <summary>
    /// Verifies the pricing section renders on landing page.
    /// </summary>
    [Test]

    public void Render_ShowsPricingSection()

    {
        //Arrange
        using var ctx = new TestContextNUnit();
        //Act
        var cut = ctx.Render<Home>();
        //Assert
        Assert.That(cut.FindAll(".section-pricing"), Has.Count.EqualTo(1));

    }

    /// <summary>
    /// Verifies exactly 3 pricing cards render in the pricing section to show the different subscription tiers.
    /// </summary>
    [Test]

    public void Render_PricingSection_ShowsThreeTierCards()

    {
        // Arrange
        using var ctx = new TestContextNUnit();
        // Act
        var cut = ctx.Render<Home>();
        // Assert
        Assert.That(cut.FindAll(".pricing-card"), Has.Count.EqualTo(3));

    }

    /// <summary>
    /// Verifies the three subscription tiers (Free, Limited, Premium) are all mentioned in the pricing section to show the different options available to users.
    /// </summary>
    [Test]

    public void Render_PricingSection_ShowsAllThreeTiers()

    {
        //Arrange
        using var ctx = new TestContextNUnit();
        //Act
        var cut = ctx.Render<Home>();

        var pricing = cut.Find(".section-pricing");
        //Assert
        Assert.Multiple(() =>

        {

            Assert.That(pricing.TextContent, Does.Contain("Free"));

            Assert.That(pricing.TextContent, Does.Contain("Limited"));

            Assert.That(pricing.TextContent, Does.Contain("Premium"));

        });

    }

    /// <summary>
    /// Verifies all three subscription tier price points ($0, $9, $19) appear in the pricing section.
    /// </summary>
    [Test]

    public void Render_PricingSection_ShowsPricePoints()

    {
        // Arrange
        using var ctx = new TestContextNUnit();
        // Act
        var cut = ctx.Render<Home>();

        var pricing = cut.Find(".section-pricing");
        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(pricing.TextContent, Does.Contain("$0"));
            Assert.That(pricing.TextContent, Does.Contain("$9"));
            Assert.That(pricing.TextContent, Does.Contain("$19"));
        });

    }
    /// <summary>
    /// Verifies the footer section renders at the bottom of landing page.
    /// </summary>
    [Test]

    public void Render_ShowsFooter()

    {
        // Arrange
        using var ctx = new TestContextNUnit();
        // Act
        var cut = ctx.Render<Home>();
        // Assert
        Assert.That(cut.FindAll(".lp-footer"), Has.Count.EqualTo(1));

    }

    /// <summary>
    /// Verfies the footer conatins the team and course credit line. 
    /// </summary>
    [Test]

    public void Render_Footer_ShowsTeamCredit()

    {
        // Arrange
        using var ctx = new TestContextNUnit();
        // Act
        var cut = ctx.Render<Home>();
        // Assert
        Assert.That(cut.Find(".lp-footer").TextContent, Does.Contain("Seattle University"));

    }

    /// <summary>
    /// Verfies the footer c ontains navigation links to About, login and signup.
    /// </summary>
    [Test]

    public void Render_Footer_ShowsNavigationLinks()

    {
        // Arrange
        using var ctx = new TestContextNUnit();
        // Act
        var cut = ctx.Render<Home>();

        var footer = cut.Find(".lp-footer");
        // Assert
        Assert.Multiple(() =>

        {

            Assert.That(footer.InnerHtml, Does.Contain("href=\"/About\""));

            Assert.That(footer.InnerHtml, Does.Contain("href=\"/login\""));

            Assert.That(footer.InnerHtml, Does.Contain("href=\"/signup\""));

        });

    }





}
