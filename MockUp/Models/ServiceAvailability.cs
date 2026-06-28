namespace MockUp.Models;

public class ServiceAvailability
{
    public int ServiceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Value { get; set; }

    /// <summary>True when the customer's tier grants any access to this service.</summary>
    public bool IsAccessible { get; set; }

    /// <summary>-1 = unlimited, 0 = no access, positive = monthly cap.</summary>
    public int MonthlyLimit { get; set; }

    /// <summary>How many times the customer has used this service this calendar month.</summary>
    public int UsedThisMonth { get; set; }

    /// <summary>Name of the lowest tier that unlocks this service (e.g. "Limited").</summary>
    public string RequiredTierName { get; set; } = string.Empty;

    public int RemainingThisMonth =>
        MonthlyLimit < 0 ? -1 : Math.Max(0, MonthlyLimit - UsedThisMonth);

    /// <summary>True when this service can be selected for a new request right now.</summary>
    public bool CanRequestNow { get; set; }

    /// <summary>Display reason when the service cannot be selected.</summary>
    public string UnavailableReason { get; set; } = string.Empty;
}
