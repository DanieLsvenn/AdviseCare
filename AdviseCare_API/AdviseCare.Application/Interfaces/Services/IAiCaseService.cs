using AdviseCare.Application.Contracts.Requests.AiCase;
using AdviseCare.Application.Contracts.Responses.AiCase;

namespace AdviseCare.Application.Interfaces.Services
{
    public interface IAiCaseService
    {
        Task<IEnumerable<GetAllAiCaseResponse>> GetAll();
        Task<GetAiCaseSuitabilityResponse> GetSuitabilityAsync(Guid ProgrammeHeadId, Guid CaseId);
        Task<AssignAiCaseResponse> AssignAsync(Guid ProgrammeHeadId, Guid CaseId, AssignAiCaseRequest request);
        Task<ReturnAiCaseResponse> ReturnAsync(Guid ProgrammeHeadId, Guid CaseId, ReturnAiCaseRequest request);
        Task<ReturnAiCaseResponse> AskForPersonAsync(Guid StudentId, Guid CaseId);
        Task HandleStudentMessageAsync(Guid CaseId, string StudentMessage, Guid? StudentMessageId = null, bool AiAttachmentConsent = false);
    }
}
