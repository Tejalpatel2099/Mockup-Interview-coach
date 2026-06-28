using System.ComponentModel.DataAnnotations;
using MockUp.Models;
using MockUp.Services;

namespace MockUp.Tests;

[TestFixture]
public class ModelValidationTests
{
    // Test 5: DuplicateUsernameException stores the conflicting username in its property and message
    [Test]
    public void DuplicateUsernameException_StoresUsernameAndIncludesItInMessage()
    {
        var ex = new DuplicateUsernameException("john");

        Assert.Multiple(() =>
        {
            Assert.That(ex.Username, Is.EqualTo("john"));
            Assert.That(ex.Message, Does.Contain("john"));
        });
    }

    [Test]
    public void SignupRequest_WithInvalidEmail_FailsValidation()
    {
        var request = new SignupRequest
        {
            Username = "validuser",
            Email = "not-an-email",
            FirstName = "John",
            LastName = "Doe",
            Password = "validpassword"
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);

        Assert.That(isValid, Is.False);
        Assert.That(results, Has.Some.Matches<ValidationResult>(r =>
            r.MemberNames.Contains(nameof(SignupRequest.Email))));
    }

    [Test]
    public void LoginRequest_WithUsernameTooShort_FailsValidation()
    {
        var request = new LoginRequest
        {
            Username = "ab",
            Password = "validpassword"
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);

        Assert.That(isValid, Is.False);
        Assert.That(results, Has.Some.Matches<ValidationResult>(r =>
            r.MemberNames.Contains(nameof(LoginRequest.Username))));
    }

    // Test 6: SignupRequest fails DataAnnotation validation when the password is too short (< 8 chars)
    [Test]
    public void SignupRequest_WithPasswordTooShort_FailsValidation()
    {
        var request = new SignupRequest
        {
            Username = "validuser",
            Email = "user@example.com",
            FirstName = "John",
            LastName = "Doe",
            Password = "short"  // minimum is 8 characters
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);

        Assert.That(isValid, Is.False);
        Assert.That(results, Has.Some.Matches<ValidationResult>(r =>
            r.MemberNames.Contains(nameof(SignupRequest.Password))));
    }
}
