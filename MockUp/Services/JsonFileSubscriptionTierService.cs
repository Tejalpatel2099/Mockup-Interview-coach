using System.Text.Json;
using MockUp.Models;

namespace MockUp.Services;

/// <summary>
/// Reads subscription tier information from JSON file
/// </summary>
public class JsonFileSubscriptionTierService
{
    // Web hosting environment to access web root path
    private readonly IWebHostEnvironment _environment;

    // Constructor to receive web hosting environment
    public JsonFileSubscriptionTierService(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    // Path to JSON file containing subscription tier data
    private string JsonFilePath => Path.Combine(_environment.WebRootPath, "data", "tiers.json");

    // Reads all subscription tiers from JSON file and returns them as a collection
    public virtual IEnumerable<SubscriptionTier> GetAll()
    {
        using var reader = File.OpenRead(JsonFilePath);
        return JsonSerializer.Deserialize<SubscriptionTier[]>(reader, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? [];
    }

    // Retrieves subscription tier by its ID
    public SubscriptionTier? GetById(int id)
    {
        return GetAll().FirstOrDefault(tier => tier.Id == id);
    }
}