namespace MockUp.Models;

public class InterviewSubmissionResult
{
    public int InterviewRequestId { get; set; }
    public IReadOnlyList<int> SelectedServiceIds { get; set; } = Array.Empty<int>();
    public bool ShouldGeneratePrep => SelectedServiceIds.Any(InterviewPrepServiceIds.IsInterviewPrepOutput);
}
