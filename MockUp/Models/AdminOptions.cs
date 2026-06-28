namespace MockUp.Models;

/// <summary>
/// Predefined admin credentials bound from configuration (Admin section).
/// </summary>
public sealed class AdminOptions
{
    public const string SectionName = "Admin";

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}
