using System.ComponentModel.DataAnnotations;
using MockUp.Models;

namespace MockUp.Tests.Models;

[TestFixture]
public class LoginRequestTests
{
    [Test]
    public void NewInstance_HasExpectedDefaults()
    {
        var request = new LoginRequest();

        Assert.Multiple(() =>
        {
            Assert.That(request.Username, Is.EqualTo(string.Empty));
            Assert.That(request.Password, Is.EqualTo(string.Empty));
            Assert.That(request.ReturnUrl, Is.Null);
        });
    }

    [Test]
    public void Properties_CanBeAssignedAndRead()
    {
        var request = new LoginRequest
        {
            Username = "alice",
            Password = "secret-password-123",
            ReturnUrl = "/dashboard"
        };

        Assert.Multiple(() =>
        {
            Assert.That(request.Username, Is.EqualTo("alice"));
            Assert.That(request.Password, Is.EqualTo("secret-password-123"));
            Assert.That(request.ReturnUrl, Is.EqualTo("/dashboard"));
        });
    }

    [Test]
    public void Validation_FailsWhenUsernameMissing()
    {
        var request = new LoginRequest
        {
            Username = string.Empty,
            Password = "anything"
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);

        Assert.That(isValid, Is.False);
        Assert.That(results, Has.Some.Matches<ValidationResult>(r =>
            r.MemberNames.Contains(nameof(LoginRequest.Username))));
    }

    [Test]
    public void Validation_FailsWhenPasswordMissing()
    {
        var request = new LoginRequest
        {
            Username = "validusername",
            Password = string.Empty
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);

        Assert.That(isValid, Is.False);
        Assert.That(results, Has.Some.Matches<ValidationResult>(r =>
            r.MemberNames.Contains(nameof(LoginRequest.Password))));
    }

    [Test]
    public void Validation_FailsWhenUsernameTooShort()
    {
        var request = new LoginRequest
        {
            Username = "ab", // minimum 3
            Password = "anything"
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);

        Assert.That(isValid, Is.False);
    }

    [Test]
    public void Validation_PassesWithRequiredFields()
    {
        var request = new LoginRequest
        {
            Username = "alice",
            Password = "anything"
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);

        Assert.That(isValid, Is.True);
        Assert.That(results, Is.Empty);
    }
}
