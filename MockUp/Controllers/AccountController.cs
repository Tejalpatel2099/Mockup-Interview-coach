using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MockUp.Services;

namespace MockUp.Controllers;

// Account management controller: handles account deletion for authenticated customers
[Authorize(Roles = CustomerAuthenticationService.CustomerRole)]
[Route("account")]
public sealed class AccountController : Controller
{
    private readonly CustomerProfileService _profileService;

    public AccountController(CustomerProfileService profileService)
    {
        _profileService = profileService;
    }

    // POST: /account/delete - Deletes the authenticated customer's account
    [HttpPost("delete")]
    public async Task<IActionResult> Delete(CancellationToken cancellationToken)
    {
        // Retrieve the customer's ID from the authentication claims
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        // If the ID claim is missing or invalid, redirect back with an error
        if (!int.TryParse(idClaim, out var customerId))
        {
            return Redirect("/profile/edit?error=delete_failed");
        }

        // Attempt to delete the customer's account using the profile service
        bool deleted;
        try
        {
            deleted = await _profileService.DeleteAsync(customerId, cancellationToken);
        }
        catch
        {
            return Redirect("/profile/edit?error=delete_failed");
        }

        // If deletion failed, redirect back with an error message
        if (!deleted)
        {
            return Redirect("/profile/edit?error=delete_failed");
        }

        // Sign the user out of the application after successful account deletion
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Redirect("/login?deleted=1");
    }
}