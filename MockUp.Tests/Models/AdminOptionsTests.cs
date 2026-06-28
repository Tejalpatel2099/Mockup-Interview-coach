using MockUp.Models;

namespace MockUp.Tests.Models;

/// <summary>

/// Unit tests for AdminOptions model.

/// </summary>

[TestFixture]

public class AdminOptionsTests

{

    [Test]

    public void SectionName_Is_Admin()

    {

        Assert.That(AdminOptions.SectionName, Is.EqualTo("Admin"));

    }

    [Test]

    public void Default_Username_Is_Empty()

    {

        var options = new AdminOptions();

        Assert.That(options.Username, Is.EqualTo(string.Empty));

    }

    [Test]

    public void Default_Password_Is_Empty()

    {

        var options = new AdminOptions();

        Assert.That(options.Password, Is.EqualTo(string.Empty));

    }

    [Test]

    public void Username_Set_Returns_Same_Value()

    {

        var options = new AdminOptions { Username = "admin" };

        Assert.That(options.Username, Is.EqualTo("admin"));

    }

    [Test]

    public void Password_Set_Returns_Same_Value()

    {

        var options = new AdminOptions { Password = "secret123" };

        Assert.That(options.Password, Is.EqualTo("secret123"));

    }

}
