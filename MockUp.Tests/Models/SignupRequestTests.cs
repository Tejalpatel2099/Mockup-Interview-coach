using System.ComponentModel.DataAnnotations;

using MockUp.Models;

namespace MockUp.Tests.Models;

[TestFixture]

public class SignupRequestTests

{

    private static SignupRequest CreateValid() => new()

    {

        Username = "testuser",

        Email = "test@seattleu.edu",

        FirstName = "John",

        LastName = "Doe",

        Password = "password123"

    };

    private static List<ValidationResult> Validate(SignupRequest request)

    {

        var results = new List<ValidationResult>();

        var context = new ValidationContext(request);

        Validator.TryValidateObject(request, context, results, validateAllProperties: true);

        return results;

    }

    [Test]

    public void Valid_SignupRequest_Passes_Validation()

    {

        var request = CreateValid();

        var results = Validate(request);

        Assert.That(results, Is.Empty);

    }

    [Test]

    public void Empty_Username_Fails_Validation()

    {

        var request = CreateValid();

        request.Username = "";

        var results = Validate(request);

        Assert.That(results, Has.Some.Matches<ValidationResult>(r => r.ErrorMessage!.Contains("Username")));

    }

    [Test]

    public void Username_Too_Short_Fails_Validation()

    {

        var request = CreateValid();

        request.Username = "ab";

        var results = Validate(request);

        Assert.That(results, Has.Some.Matches<ValidationResult>(r => r.ErrorMessage!.Contains("at least 3")));

    }

    [Test]

    public void Username_At_Minimum_Length_Passes()

    {

        var request = CreateValid();

        request.Username = "abc";

        var results = Validate(request);

        Assert.That(results, Is.Empty);

    }

    [Test]

    public void Username_Over_Maximum_Length_Fails()

    {

        var request = CreateValid();

        request.Username = new string('a', 51);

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

    public void Valid_Email_Passes_Validation()

    {

        var request = CreateValid();

        request.Email = "user@example.com";

        var results = Validate(request);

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

    public void Valid_FirstName_Passes_Validation()

    {

        var request = CreateValid();

        request.FirstName = "Jane";

        var results = Validate(request);

        Assert.That(results, Is.Empty);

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

    public void Valid_LastName_Passes_Validation()

    {

        var request = CreateValid();

        request.LastName = "Smith";

        var results = Validate(request);

        Assert.That(results, Is.Empty);

    }

    [Test]

    public void Empty_Password_Fails_Validation()

    {

        var request = CreateValid();

        request.Password = "";

        var results = Validate(request);

        Assert.That(results, Has.Some.Matches<ValidationResult>(r => r.ErrorMessage!.Contains("Password")));

    }

    [Test]

    public void Password_Too_Short_Fails_Validation()

    {

        var request = CreateValid();

        request.Password = "short";

        var results = Validate(request);

        Assert.That(results, Has.Some.Matches<ValidationResult>(r => r.ErrorMessage!.Contains("at least 8")));

    }

    [Test]

    public void Password_At_Minimum_Length_Passes()

    {

        var request = CreateValid();

        request.Password = "12345678";

        var results = Validate(request);

        Assert.That(results, Is.Empty);

    }

    [Test]

    public void Password_Over_Maximum_Length_Fails()

    {

        var request = CreateValid();

        request.Password = new string('x', 101);

        var results = Validate(request);

        Assert.That(results, Is.Not.Empty);

    }


}
