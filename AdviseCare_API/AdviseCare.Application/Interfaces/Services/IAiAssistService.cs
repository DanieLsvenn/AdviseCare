using AdviseCare.Application.Contracts.Requests.AiAssist;
using AdviseCare.Application.Contracts.Responses.AiAssist;

namespace AdviseCare.Application.Interfaces.Services
{
    public interface IAiAssistService
    {
        Task<SuggestReplyAiAssistResponse> SuggestReplyAsync(Guid AdvisorId, SuggestReplyAiAssistRequest request);
        Task<SummarizeAiAssistResponse> SummarizeAsync(Guid AdvisorId, SummarizeAiAssistRequest request);
    }
}
