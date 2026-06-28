namespace MockUp.Models;

// It represents the user profile information obtained from Google after a successful authentication
// It includes the unique provider key (Google's user ID), email, and optionally the first and last name of the user
// This model is used to create or link a local user account in the application based on the Google profile information
public sealed record GoogleSignInProfile(
    string ProviderKey,
    string Email,
    string? FirstName,
    string? LastName);
