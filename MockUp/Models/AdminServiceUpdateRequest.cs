namespace MockUp.Models;

/// <summary>
/// Represents the editable service/product catalog fields for an admin update.
/// </summary>
public sealed class AdminServiceUpdateRequest
{
    public int ServiceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public int FreeLimit { get; set; }
    public int LimitedLimit { get; set; }
    public int PremiumLimit { get; set; }

    /// <summary>
    /// Returns the first tier that grants access based on the configured limits.
    /// </summary>
    public int RequiredTierId => FreeLimit != 0 ? 1 : LimitedLimit != 0 ? 2 : PremiumLimit != 0 ? 3 : 0;

    /// <summary>
    /// Flag preserved in the services table.
    /// </summary>
    public bool IsPremiumOnly => FreeLimit == 0;
}
