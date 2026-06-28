using MockUp.Models;

namespace MockUp.Tests.Models;

[TestFixture]

public class AdminServiceUpdateRequestTests

{

    [Test]

    public void Default_ServiceId_Is_Zero()

    {

        var request = new AdminServiceUpdateRequest();

        Assert.That(request.ServiceId, Is.EqualTo(0));

    }

    [Test]

    public void Default_Name_Is_Empty()

    {

        var request = new AdminServiceUpdateRequest();

        Assert.That(request.Name, Is.EqualTo(string.Empty));

    }

    [Test]

    public void Default_Description_Is_Empty()

    {

        var request = new AdminServiceUpdateRequest();

        Assert.That(request.Description, Is.EqualTo(string.Empty));

    }

    [Test]

    public void Default_Category_Is_Empty()

    {

        var request = new AdminServiceUpdateRequest();

        Assert.That(request.Category, Is.EqualTo(string.Empty));

    }

    [Test]

    public void Default_Value_Is_Zero()

    {

        var request = new AdminServiceUpdateRequest();

        Assert.That(request.Value, Is.EqualTo(0m));

    }

    [Test]

    public void Default_FreeLimit_Is_Zero()

    {

        var request = new AdminServiceUpdateRequest();

        Assert.That(request.FreeLimit, Is.EqualTo(0));

    }

    [Test]

    public void Default_LimitedLimit_Is_Zero()

    {

        var request = new AdminServiceUpdateRequest();

        Assert.That(request.LimitedLimit, Is.EqualTo(0));

    }

    [Test]

    public void Default_PremiumLimit_Is_Zero()

    {

        var request = new AdminServiceUpdateRequest();

        Assert.That(request.PremiumLimit, Is.EqualTo(0));

    }

    [Test]

    public void ServiceId_Set_Returns_Same_Value()

    {

        var request = new AdminServiceUpdateRequest { ServiceId = 5 };

        Assert.That(request.ServiceId, Is.EqualTo(5));

    }

    [Test]

    public void Name_Set_Returns_Same_Value()

    {

        var request = new AdminServiceUpdateRequest { Name = "Voice Interview" };

        Assert.That(request.Name, Is.EqualTo("Voice Interview"));

    }

    [Test]

    public void Value_Set_Returns_Same_Value()

    {

        var request = new AdminServiceUpdateRequest { Value = 14.99m };

        Assert.That(request.Value, Is.EqualTo(14.99m));

    }

    [Test]

    public void RequiredTierId_Returns_1_When_FreeLimit_Is_NonZero()

    {

        var request = new AdminServiceUpdateRequest { FreeLimit = 3, LimitedLimit = 5, PremiumLimit = -1 };

        Assert.That(request.RequiredTierId, Is.EqualTo(1));

    }

    [Test]

    public void RequiredTierId_Returns_2_When_Only_LimitedLimit_Is_NonZero()

    {

        var request = new AdminServiceUpdateRequest { FreeLimit = 0, LimitedLimit = 5, PremiumLimit = -1 };

        Assert.That(request.RequiredTierId, Is.EqualTo(2));

    }

    [Test]

    public void RequiredTierId_Returns_3_When_Only_PremiumLimit_Is_NonZero()

    {

        var request = new AdminServiceUpdateRequest { FreeLimit = 0, LimitedLimit = 0, PremiumLimit = -1 };

        Assert.That(request.RequiredTierId, Is.EqualTo(3));

    }

    [Test]

    public void RequiredTierId_Returns_0_When_All_Limits_Are_Zero()

    {

        var request = new AdminServiceUpdateRequest { FreeLimit = 0, LimitedLimit = 0, PremiumLimit = 0 };

        Assert.That(request.RequiredTierId, Is.EqualTo(0));

    }

    [Test]

    public void RequiredTierId_Returns_1_When_FreeLimit_Is_Unlimited()

    {

        var request = new AdminServiceUpdateRequest { FreeLimit = -1, LimitedLimit = -1, PremiumLimit = -1 };

        Assert.That(request.RequiredTierId, Is.EqualTo(1));

    }

    [Test]

    public void RequiredTierId_Returns_2_When_Free_Is_Zero_And_Limited_Is_Unlimited()

    {

        var request = new AdminServiceUpdateRequest { FreeLimit = 0, LimitedLimit = -1, PremiumLimit = -1 };

        Assert.That(request.RequiredTierId, Is.EqualTo(2));

    }

    [Test]

    public void IsPremiumOnly_Returns_True_When_FreeLimit_Is_Zero()

    {

        var request = new AdminServiceUpdateRequest { FreeLimit = 0, LimitedLimit = 5, PremiumLimit = -1 };

        Assert.That(request.IsPremiumOnly, Is.True);

    }

    [Test]

    public void IsPremiumOnly_Returns_False_When_FreeLimit_Is_NonZero()

    {

        var request = new AdminServiceUpdateRequest { FreeLimit = 3, LimitedLimit = 5, PremiumLimit = -1 };

        Assert.That(request.IsPremiumOnly, Is.False);

    }

    [Test]

    public void IsPremiumOnly_Returns_False_When_FreeLimit_Is_Unlimited()

    {

        var request = new AdminServiceUpdateRequest { FreeLimit = -1 };

        Assert.That(request.IsPremiumOnly, Is.False);

    }

    [Test]

    public void IsPremiumOnly_Returns_True_When_All_Zero_Except_Premium()

    {

        var request = new AdminServiceUpdateRequest { FreeLimit = 0, LimitedLimit = 0, PremiumLimit = 10 };

        Assert.That(request.IsPremiumOnly, Is.True);

    }


}
