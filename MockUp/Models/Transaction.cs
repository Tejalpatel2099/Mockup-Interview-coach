namespace MockUp.Models;

public class Transaction
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int ServiceOrProductId { get; set; }
    public int? InterviewRequestId { get; set; }
    public DateTime TransactionDate { get; set; } = DateTime.UtcNow;
    public int QuantityUsed { get; set; } = 1;
    public decimal ValueAtTime { get; set; }
    public string TierAtTime { get; set; } = string.Empty;
}
