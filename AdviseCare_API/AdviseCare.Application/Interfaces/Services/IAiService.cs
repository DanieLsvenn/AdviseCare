using AdviseCare.Application.DTOs;

namespace AdviseCare.Application.Interfaces.Services;

public interface IAiService
{
    bool IsConfigured { get; }
    int MaxAiRepliesPerCasePerDay { get; }

    Task<AiCallResult> SuggestReplyAsync(
        Guid caseId,
        Guid requestedBy,
        string category,
        string subject,
        IReadOnlyList<AiThreadMessage> messages,
        string? instruction,
        CancellationToken cancellationToken = default);

    Task<AiCallResult> SummarizeThreadAsync(
        Guid caseId,
        Guid requestedBy,
        string category,
        string subject,
        IReadOnlyList<AiThreadMessage> messages,
        CancellationToken cancellationToken = default);

    Task<AiCallResult> AnswerAsAdvisorAsync(
        Guid caseId,
        Guid requestedBy,
        string category,
        string subject,
        IReadOnlyList<AiThreadMessage> messages,
        CancellationToken cancellationToken = default);
}
