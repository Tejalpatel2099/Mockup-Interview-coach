using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MockUp.Models;
using MockUp.Services;

namespace MockUp.Controllers;

/// <summary>
/// Provides endpoints for customer transaction history.
/// </summary>
[ApiController]
[Route("api/transactions")]
[Authorize]
public class TransactionsController : ControllerBase
{
    private readonly TransactionDirectoryService _transactionService;
    private readonly ServiceOrProductRepository _serviceRepo;

    public TransactionsController(
        TransactionDirectoryService transactionService,
        ServiceOrProductRepository serviceRepo)
    {
        _transactionService = transactionService;
        _serviceRepo = serviceRepo;
    }

    /// <summary>
    /// Returns all transactions for the currently authenticated customer,
    /// joined with service names and sorted by most recent first.
    /// CustomerId is always derived from the auth context — never from query parameters.
    /// </summary>
    [HttpGet("my")]
    public async Task<IActionResult> GetMy(CancellationToken cancellationToken)
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(idClaim, out var customerId))
        {
            return Unauthorized();
        }

        var allTransactions = await _transactionService.GetAllAsync(cancellationToken);
        var services = await _serviceRepo.GetAllAsync(cancellationToken);

        var serviceNames = services.ToDictionary(s => s.Id, s => s.Name);

        var result = allTransactions
            .Where(t => t.CustomerId == customerId)
            .OrderByDescending(t => t.TransactionDate)
            .Select(t => new TransactionSummary
            {
                Id = t.Id,
                ServiceName = serviceNames.TryGetValue(t.ServiceOrProductId, out var name)
                    ? name
                    : $"Service #{t.ServiceOrProductId}",
                ValueAtTime = t.ValueAtTime,
                TierAtTime = t.TierAtTime,
                TransactionDate = t.TransactionDate
            })
            .ToList();

        return Ok(result);
    }
}
