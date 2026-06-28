namespace MockUp.Models;

public class ServiceOrProduct
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public bool IsPremiumOnly { get; set; }
    public bool IsAvailable { get; set; } = true;
}
