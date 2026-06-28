using MockUp.Models;

namespace MockUp.Tests.Models;

[TestFixture]

public class ServiceAvailabilityTests

{

    [Test]

    public void Default_ServiceId_Is_Zero()

    {

        var sa = new ServiceAvailability();

        Assert.That(sa.ServiceId, Is.EqualTo(0));

    }

    [Test]

    public void Default_Name_Is_Empty()

    {

        var sa = new ServiceAvailability();

        Assert.That(sa.Name, Is.EqualTo(string.Empty));

    }

    [Test]

    public void Default_Description_Is_Empty()

    {

        var sa = new ServiceAvailability();

        Assert.That(sa.Description, Is.EqualTo(string.Empty));

    }

    [Test]

    public void Default_Category_Is_Empty()

    {

        var sa = new ServiceAvailability();

        Assert.That(sa.Category, Is.EqualTo(string.Empty));

    }

    [Test]

    public void Default_IsAccessible_Is_False()

    {

        var sa = new ServiceAvailability();

        Assert.That(sa.IsAccessible, Is.False);

    }

    [Test]

    public void Default_MonthlyLimit_Is_Zero()

    {

        var sa = new ServiceAvailability();

        Assert.That(sa.MonthlyLimit, Is.EqualTo(0));

    }

    [Test]

    public void Default_UsedThisMonth_Is_Zero()

    {

        var sa = new ServiceAvailability();

        Assert.That(sa.UsedThisMonth, Is.EqualTo(0));

    }

    [Test]

    public void Default_RequiredTierName_Is_Empty()

    {

        var sa = new ServiceAvailability();

        Assert.That(sa.RequiredTierName, Is.EqualTo(string.Empty));

    }

    [Test]

    public void RemainingThisMonth_Unlimited_Returns_Negative_One()

    {

        var sa = new ServiceAvailability { MonthlyLimit = -1, UsedThisMonth = 5 };

        Assert.That(sa.RemainingThisMonth, Is.EqualTo(-1));

    }

    [Test]

    public void RemainingThisMonth_WithUsage_Returns_Difference()

    {

        var sa = new ServiceAvailability { MonthlyLimit = 10, UsedThisMonth = 3 };

        Assert.That(sa.RemainingThisMonth, Is.EqualTo(7));

    }

    [Test]

    public void RemainingThisMonth_FullyUsed_Returns_Zero()

    {

        var sa = new ServiceAvailability { MonthlyLimit = 5, UsedThisMonth = 5 };

        Assert.That(sa.RemainingThisMonth, Is.EqualTo(0));

    }

    [Test]

    public void RemainingThisMonth_OverUsed_Returns_Zero_Not_Negative()

    {

        var sa = new ServiceAvailability { MonthlyLimit = 3, UsedThisMonth = 7 };

        Assert.That(sa.RemainingThisMonth, Is.EqualTo(0));

    }

    [Test]

    public void RemainingThisMonth_ZeroLimit_ZeroUsage_Returns_Zero()

    {

        var sa = new ServiceAvailability { MonthlyLimit = 0, UsedThisMonth = 0 };

        Assert.That(sa.RemainingThisMonth, Is.EqualTo(0));

    }

    [Test]

    public void RemainingThisMonth_NoUsage_Returns_Full_Limit()

    {

        var sa = new ServiceAvailability { MonthlyLimit = 10, UsedThisMonth = 0 };

        Assert.That(sa.RemainingThisMonth, Is.EqualTo(10));

    }


}
