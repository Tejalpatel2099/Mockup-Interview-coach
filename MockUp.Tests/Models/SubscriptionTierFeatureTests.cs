using MockUp.Models;

namespace MockUp.Tests.Models;

/// <summary>

/// Unit tests for SubscriptionTierFeature model.

/// </summary>

[TestFixture]

public class SubscriptionTierFeatureTests

{

    [Test]

    public void Default_Text_Is_Empty()

    {

        var feature = new SubscriptionTierFeature();

        Assert.That(feature.Text, Is.EqualTo(string.Empty));

    }

    [Test]

    public void Default_IsPremiumOnly_Is_False()

    {

        var feature = new SubscriptionTierFeature();

        Assert.That(feature.IsPremiumOnly, Is.False);

    }

    [Test]

    public void Text_Set_Returns_Same_Value()

    {

        var feature = new SubscriptionTierFeature { Text = "Unlimited interviews" };

        Assert.That(feature.Text, Is.EqualTo("Unlimited interviews"));

    }

    [Test]

    public void IsPremiumOnly_Set_True_Returns_True()

    {

        var feature = new SubscriptionTierFeature { IsPremiumOnly = true };

        Assert.That(feature.IsPremiumOnly, Is.True);

    }

}
