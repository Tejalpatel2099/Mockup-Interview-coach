namespace MockUp.Models;

/// <summary>
/// API response shape for a single transaction, including the resolved service name.
/// </summary>
public sealed class TransactionSummary
{
    public int Id { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public decimal ValueAtTime { get; set; }
    public string TierAtTime { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; }
}
