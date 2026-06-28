using MockUp.Models;

namespace MockUp.Services;

public interface IPracticeAnswerFeedbackStore
{
    Task SaveAsync(PracticeAnswerFeedbackAttempt attempt, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PracticeAnswerFeedbackAttempt>> GetByInterviewRequestAsync(
        int customerId,
        int interviewRequestId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PracticeAnswerFeedbackAttempt>> GetByQuestionAsync(
        int customerId,
        int interviewRequestId,
        int questionIndex,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        string attemptId,
        int customerId,
        CancellationToken cancellationToken = default);
}
