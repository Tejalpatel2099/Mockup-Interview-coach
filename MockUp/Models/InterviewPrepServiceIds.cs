namespace MockUp.Models;

/// <summary>
/// Stable MySQL service identifiers for interview-prep output sections.
/// These IDs are intentionally used as service codes throughout the app.
/// </summary>
public static class InterviewPrepServiceIds
{
    public const int JobSummary = 1;
    public const int CompanyBrief = 2;
    public const int ElevatorPitch = 3;
    public const int FitAnalysis = 4;
    public const int PracticeQuestions = 5;
    public const int InterviewerQuestions = 6;
    public const int ResumeTalkingPoints = 7;
    public const int PracticeAnswerFeedback = 8;

    public static readonly IReadOnlyList<int> All =
    [
        JobSummary,
        CompanyBrief,
        ElevatorPitch,
        FitAnalysis,
        PracticeQuestions,
        InterviewerQuestions,
        ResumeTalkingPoints
    ];

    public static bool IsInterviewPrepOutput(int serviceId) => All.Contains(serviceId);
}
