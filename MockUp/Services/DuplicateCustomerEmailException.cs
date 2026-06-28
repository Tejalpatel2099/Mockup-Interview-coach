namespace MockUp.Services;

/// <summary>
/// Indicates that an email address is already assigned to another customer account
/// </summary>
public sealed class DuplicateCustomerEmailException : Exception
{
    // Creates a new instance of the exception with the specified email and an optional inner exception
    public DuplicateCustomerEmailException(string email, Exception? innerException = null)
        : base($"A customer with email '{email}' already exists.", innerException)
    {
        Email = email;
    }

    public string Email { get; }
}
