using MockUp.Services;

namespace MockUp.Tests.Models;

[TestFixture]

public class DuplicateUsernameExceptionTests

{

    [Test]

    public void Constructor_Stores_Username()

    {

        var ex = new DuplicateUsernameException("jdoe");

        Assert.That(ex.Username, Is.EqualTo("jdoe"));

    }

    [Test]

    public void Message_Contains_Username()

    {

        var ex = new DuplicateUsernameException("jdoe");

        Assert.That(ex.Message, Does.Contain("jdoe"));

    }

    [Test]

    public void Empty_Username_Still_Works()

    {

        var ex = new DuplicateUsernameException("");

        Assert.That(ex.Username, Is.EqualTo(""));

    }
    [Test]
    public void InnerException_Is_Null_When_Not_Provided()
    {
        var ex = new DuplicateUsernameException("jdoe");
        Assert.That(ex.InnerException, Is.Null);
    }

    [Test]
    public void InnerException_Is_Stored_When_Provided()
    {
        var inner = new InvalidOperationException("db error");
        var ex = new DuplicateUsernameException("jdoe", inner);
        Assert.That(ex.InnerException, Is.SameAs(inner));
    }

    [Test]
    public void Is_Subclass_Of_Exception()
    {
        var ex = new DuplicateUsernameException("test");
        Assert.That(ex, Is.InstanceOf<Exception>());
    }


}
