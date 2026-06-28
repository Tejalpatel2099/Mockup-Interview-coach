namespace MockUp.Models;
/// <summary>
/// Represents a feature that is included in a subscription tier
/// </summary>
public class SubscriptionTierFeature
{
    public string Text { get; set; } = string.Empty;
    public bool IsPremiumOnly { get; set; }
}