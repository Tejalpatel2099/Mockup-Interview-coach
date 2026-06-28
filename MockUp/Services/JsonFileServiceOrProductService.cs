using System.Text.Json;
using MockUp.Models;

namespace MockUp.Services;

public class JsonFileServiceOrProductService
{
    private readonly IWebHostEnvironment _environment;

    public JsonFileServiceOrProductService(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    private string JsonFilePath => Path.Combine(_environment.WebRootPath, "data", "services.json");

    public virtual IEnumerable<ServiceOrProduct> GetAll()
    {
        using var reader = File.OpenRead(JsonFilePath);
        return JsonSerializer.Deserialize<ServiceOrProduct[]>(reader,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
    }

    public virtual ServiceOrProduct? GetById(int id)
    {
        return GetAll().FirstOrDefault(s => s.Id == id);
    }
}
