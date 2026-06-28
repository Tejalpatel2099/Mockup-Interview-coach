using MockUp.Models;

namespace MockUp.Services;

/// <summary>
/// Active storage contract for generated interview-prep AI output.
/// </summary>
public interface IInterviewPrepResultStore
{
    Task SaveAsync(InterviewPrepResult result, CancellationToken cancellationToken = default);

    Task<InterviewPrepResult?> GetByRequestIdAsync(int requestId, CancellationToken cancellationToken = default);
}
