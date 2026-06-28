namespace MockUp.Models;

/// <summary>
/// Generated interview-prep content tied to a single InterviewRequest.
/// Produced by the AI generator and cached so the prep page is fast on revisit.
/// </summary>
public class InterviewPrepResult
{
    public int Id { get; set; }
    public int InterviewRequestId { get; set; }
    public List<int> SelectedServiceIds { get; set; } = new();
    public string CompanyBrief { get; set; } = string.Empty;
    public List<string> JobAnalysis { get; set; } = new();
    public List<TailoredQuestion> TailoredQuestions { get; set; } = new();
    public List<string> ResumeAlignment { get; set; } = new();
    public FitAssessment? FitAssessment { get; set; }
    public List<string> InterviewerQuestions { get; set; } = new();
    public string ElevatorPitch { get; set; } = string.Empty;
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
}

public class FitAssessment
{
    /// <summary>Specific resume points that align with the role.</summary>
    public List<string> Strengths { get; set; } = new();

    /// <summary>Specific gaps the candidate should be prepared to address.</summary>
    public List<string> Gaps { get; set; } = new();
}

public class TailoredQuestion
{
    /// <summary>Question text.</summary>
    public string Question { get; set; } = string.Empty;

    /// <summary>One of "behavioral", "technical", or "case".</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Why this question is relevant for this role / candidate.</summary>
    public string Why { get; set; } = string.Empty;
}
