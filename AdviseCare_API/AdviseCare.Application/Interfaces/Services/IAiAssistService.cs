using AdviseCare.Application.Contracts.Responses.Ai;

namespace AdviseCare.Application.Interfaces.Services;

public interface IAiAssistService
{
    Task<AiDraftResponse> SuggestReplyAsync(Guid advisorId, Guid caseId, string? instruction, CancellationToken cancellationToken = default);
    Task<AiSummaryResponse> SummarizeThreadAsync(Guid advisorId, Guid caseId, CancellationToken cancellationToken = default);
}
