using System.ComponentModel.DataAnnotations;
using MockUp.Models;

namespace MockUp.Tests.Models;

[TestFixture]
public class UpdateProfileRequestTests
{
    private static UpdateProfileRequest CreateValid() => new()
    {
        FirstName = "Alice",
        LastName = "Smith",
        Email = "alice@example.com"
    };

    private static List<ValidationResult> Validate(UpdateProfileRequest request)
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(request);
        Validator.TryValidateObject(request, context, results, validateAllProperties: true);
        return results;
    }

    [Test]
    public void Valid_Request_Passes_Validation()
    {
        var results = Validate(CreateValid());
        Assert.That(results, Is.Empty);
    }

    [Test]
    public void Empty_FirstName_Fails_Validation()
    {
        var request = CreateValid();
        request.FirstName = "";
        var results = Validate(request);
        Assert.That(results, Has.Some.Matches<ValidationResult>(r => r.ErrorMessage!.Contains("First name")));
    }

    [Test]
    public void FirstName_Over_Maximum_Length_Fails_Validation()
    {
        var request = CreateValid();
        request.FirstName = new string('a', 51);
        var results = Validate(request);
        Assert.That(results, Is.Not.Empty);
    }

    [Test]
    public void Empty_LastName_Fails_Validation()
    {
        var request = CreateValid();
        request.LastName = "";
        var results = Validate(request);
        Assert.That(results, Has.Some.Matches<ValidationResult>(r => r.ErrorMessage!.Contains("Last name")));
    }

    [Test]
    public void LastName_Over_Maximum_Length_Fails_Validation()
    {
        var request = CreateValid();
        request.LastName = new string('z', 51);
        var results = Validate(request);
        Assert.That(results, Is.Not.Empty);
    }

    [Test]
    public void Empty_Email_Fails_Validation()
    {
        var request = CreateValid();
        request.Email = "";
        var results = Validate(request);
        Assert.That(results, Has.Some.Matches<ValidationResult>(r => r.ErrorMessage!.Contains("Email")));
    }

    [Test]
    public void Invalid_Email_Format_Fails_Validation()
    {
        var request = CreateValid();
        request.Email = "not-an-email";
        var results = Validate(request);
        Assert.That(results, Is.Not.Empty);
    }

    [Test]
    public void Email_Over_Maximum_Length_Fails_Validation()
    {
        var request = CreateValid();
        request.Email = new string('a', 90) + "@example.com";
        var results = Validate(request);
        Assert.That(results, Is.Not.Empty);
    }

    [Test]
    public void Username_And_Password_Properties_Do_Not_Exist()
    {
        var type = typeof(UpdateProfileRequest);
        Assert.Multiple(() =>
        {
            Assert.That(type.GetProperty("Username"), Is.Null, "Username must not be on UpdateProfileRequest");
            Assert.That(type.GetProperty("PasswordHash"), Is.Null, "PasswordHash must not be on UpdateProfileRequest");
        });
    }
}
