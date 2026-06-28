namespace MockUp.Services;

/// <summary>
/// Signals that a signup attempt failed because the requested username already exists.
/// It keeps the duplicate-username case separate from generic database errors so
/// callers can show a specific message to the user.
/// </summary>
public sealed class DuplicateUsernameException : Exception
{
    public DuplicateUsernameException(string username, Exception? innerException = null)
        : base($"Username '{username}' already exists.", innerException)
    {
        // Store conflicting username for UI messages or logging
        Username = username;
    }

    // Username that triggered the uniqueness conflict
    public string Username { get; }
}