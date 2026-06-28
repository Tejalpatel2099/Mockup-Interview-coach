namespace MockUp.Models;
/// <summary>
/// Represents a subscription tier in the application
/// It defines the limits and feedback level for each tier of service
/// </summary>
public class SubscriptionTier
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal MonthlyPrice { get; set; }
    public bool IsPopular { get; set; }
    public bool IsPreselected { get; set; }
    // The rank of the tier, where a lower number indicates a higher tier 
    public int TierRank { get; set; }
    public int MaxJobAnalyses { get; set; }
    public int MaxCompanyBriefs { get; set; }
    public int MaxVoiceInterviews { get; set; }
    public string FeedbackLevel { get; set; } = string.Empty;

    // Dictionary mapping service IDs to their monthly limits for this tier
    public Dictionary<int, int> ServiceMonthlyLimits { get; set; } = new();

    // Returns the monthly limit for a specific service, or 0 if not defined for this tier
    public int GetMonthlyLimitForService(int serviceId)
        => ServiceMonthlyLimits.TryGetValue(serviceId, out var limit) ? limit : 0;
}
