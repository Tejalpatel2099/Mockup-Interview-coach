namespace MockUp.Models;

// Represents one subscription tier's quota for a specific service
public sealed class TierServiceLimit
{
    public int TierId { get; set; }
    public ServiceOrProduct Service { get; set; } = new();
    public int MonthlyLimit { get; set; }
}