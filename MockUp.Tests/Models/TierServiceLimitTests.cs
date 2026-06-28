using MockUp.Models;

namespace MockUp.Tests.Models;

[TestFixture]

public class TierServiceLimitTests

{

    [Test]

    public void Default_TierId_Is_Zero()

    {

        var limit = new TierServiceLimit();

        Assert.That(limit.TierId, Is.EqualTo(0));

    }

    [Test]

    public void Default_Service_Is_New_ServiceOrProduct()

    {

        var limit = new TierServiceLimit();

        Assert.That(limit.Service, Is.Not.Null);

        Assert.That(limit.Service.Name, Is.EqualTo(string.Empty));

    }

    [Test]

    public void Default_MonthlyLimit_Is_Zero()

    {

        var limit = new TierServiceLimit();

        Assert.That(limit.MonthlyLimit, Is.EqualTo(0));

    }

    [Test]

    public void TierId_Set_Returns_Same_Value()

    {

        var limit = new TierServiceLimit { TierId = 3 };

        Assert.That(limit.TierId, Is.EqualTo(3));

    }

    [Test]

    public void MonthlyLimit_Set_Returns_Same_Value()

    {

        var limit = new TierServiceLimit { MonthlyLimit = 10 };

        Assert.That(limit.MonthlyLimit, Is.EqualTo(10));

    }

    [Test]

    public void MonthlyLimit_Negative_One_Means_Unlimited()

    {

        var limit = new TierServiceLimit { MonthlyLimit = -1 };

        Assert.That(limit.MonthlyLimit, Is.EqualTo(-1));

    }

    [Test]

    public void Service_Set_Returns_Same_Instance()

    {

        var service = new ServiceOrProduct { Id = 5, Name = "Voice Interview" };

        var limit = new TierServiceLimit { Service = service };

        Assert.That(limit.Service.Id, Is.EqualTo(5));

        Assert.That(limit.Service.Name, Is.EqualTo("Voice Interview"));

    }


}
