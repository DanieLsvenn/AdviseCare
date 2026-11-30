using AdviseCare.Application.DTOs;

namespace AdviseCare.Application.Interfaces.Services
{
    // The one place that talks to the AI: limits, redaction and the AIREQUESTS row of every call
    public interface IAiService
    {
        bool IsConfigured { get; }
        int MaxAiRepliesPerCasePerDay { get; }
        Task<AiCallResult> SuggestReplyAsync(Guid CaseId, Guid RequestedBy, AiThreadInput Input, string Instruction);
        Task<AiCallResult> SummarizeAsync(Guid CaseId, Guid RequestedBy, AiThreadInput Input);
        Task<AiCallResult> AnswerAsAdvisorAsync(Guid CaseId, AiThreadInput Input);
    }
}
