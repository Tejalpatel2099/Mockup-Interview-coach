namespace MockUp.Models;

public class PracticeAnswerFeedbackAttempt
{
    public string Id { get; set; } = string.Empty;
    public int CustomerId { get; set; }
    public int InterviewRequestId { get; set; }
    public int QuestionIndex { get; set; }
    public string QuestionText { get; set; } = string.Empty;
    public string AnswerText { get; set; } = string.Empty;
    public string OverallBand { get; set; } = string.Empty;
    public List<string> Strengths { get; set; } = new();
    public List<string> Improvements { get; set; } = new();
    public string ModelPhrasing { get; set; } = string.Empty;
    public int ServiceId { get; set; } = InterviewPrepServiceIds.PracticeAnswerFeedback;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
