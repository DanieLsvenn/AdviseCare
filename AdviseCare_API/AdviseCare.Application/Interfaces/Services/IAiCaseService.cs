using AdviseCare.Application.Contracts.Responses.Ai;

namespace AdviseCare.Application.Interfaces.Services;

public interface IAiCaseService
{
    Task<AiSuitabilityResponse> GetSuitabilityAsync(Guid programmeHeadId, Guid caseId);
    Task AssignToAiAsync(Guid programmeHeadId, Guid caseId, string? note);
    Task ReturnToHumanAsync(Guid programmeHeadId, Guid caseId, string reason);
    Task AskForPersonAsync(Guid studentId, Guid caseId);
    Task<List<AiHandledCaseResponse>> GetAiHandledCasesAsync();
    Task HandleStudentMessageAsync(Guid caseId, string studentMessage);
}
