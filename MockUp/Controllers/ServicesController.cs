using Microsoft.AspNetCore.Mvc;
using MockUp.Services;

namespace MockUp.Controllers;

/// <summary>
/// Provides endpoints for fetching service information, including availability status
/// </summary>
[ApiController]
[Route("[controller]")]
public class ServicesController : ControllerBase
{
    private readonly ServiceOrProductRepository _repository;

    public ServicesController(ServiceOrProductRepository repository)
    {
        _repository = repository;
    }

    // Returns all active services for display
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var all = await _repository.GetAllAsync(cancellationToken);
        // Customer-facing API only returns active services
        return Ok(all.Where(s => s.IsAvailable));
    }

    // Returns details for a specific service by ID, if it is active
    [HttpGet("{id}")]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken)
    {
        var service = await _repository.GetByIdAsync(id, cancellationToken);
        if (service is null || !service.IsAvailable) return NotFound();
        return Ok(service);
    }
}