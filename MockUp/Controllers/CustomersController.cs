using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MockUp.Models;
using MockUp.Services;

namespace MockUp.Controllers;

/// <summary>
/// Provides endpoints for managing customer profile data.
/// </summary>
[ApiController]
[Route("api/customers")]
[Authorize]
public class CustomersController : ControllerBase
{
    private readonly CustomerProfileService _profileService;

    public CustomersController(CustomerProfileService profileService)
    {
        _profileService = profileService;
    }

    /// <summary>
    /// Updates a customer's first name, last name, and email.
    /// Username and password cannot be changed through this endpoint.
    /// </summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateProfile(int id, [FromBody] UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .ToList();
            return BadRequest(new { errors });
        }

        var callerIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(callerIdClaim, out var callerId) || callerId != id)
        {
            return Forbid();
        }

        var updated = await _profileService.UpdateProfileAsync(
            id, request.FirstName, request.LastName, request.Email, cancellationToken);

        if (!updated)
        {
            return BadRequest(new { errors = new[] { "Customer not found or could not be updated." } });
        }

        return Ok(new { message = "Profile updated successfully." });
    }
}
