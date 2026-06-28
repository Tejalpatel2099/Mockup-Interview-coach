namespace MockUp.Models;

/// <summary>
/// A single interview prep request submitted by a customer.
/// </summary>
public class InterviewRequest
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string JobTitle { get; set; } = string.Empty;
    public string JobDescription { get; set; } = string.Empty;
    public string? JobListingUrl { get; set; }
    public string ResumeFilename { get; set; } = string.Empty;
    public string ResumeContentType { get; set; } = string.Empty;
    public byte[] ResumeData { get; set; } = Array.Empty<byte>();
    public string? CoverLetterFilename { get; set; }
    public string? CoverLetterContentType { get; set; }
    public byte[]? CoverLetterData { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
