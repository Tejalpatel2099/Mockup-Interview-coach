namespace MockUp.Models;

public class PracticeAnswerFeedbackResult
{
    public bool IsLimitReached { get; set; }
    public string UpgradeMessage { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public string OverallBand { get; set; } = string.Empty;
    public List<string> Strengths { get; set; } = new();
    public List<string> Improvements { get; set; } = new();
    public string ModelPhrasing { get; set; } = string.Empty;
}
