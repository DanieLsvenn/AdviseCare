using AdviseCare.Application.Contracts.Responses.Ai;
using AdviseCare.Application.DTOs;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Repository;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;

namespace AdviseCare.Application.Services;

public sealed class AiAssistService : IAiAssistService
{
    private readonly IGenericRepository<Case> _caseRepository;
    private readonly IGenericRepository<Casemessage> _caseMessageRepository;
    private readonly IAiService _aiService;
    private readonly IActivityLogService _activityLogService;
    private readonly IAccessGuardService _accessGuardService;

    public AiAssistService(
        IGenericRepository<Case> caseRepository,
        IGenericRepository<Casemessage> caseMessageRepository,
        IAiService aiService,
        IActivityLogService activityLogService,
        IAccessGuardService accessGuardService)
    {
        _caseRepository = caseRepository;
        _caseMessageRepository = caseMessageRepository;
        _aiService = aiService;
        _activityLogService = activityLogService;
        _accessGuardService = accessGuardService;
    }

    public async Task<AiDraftResponse> SuggestReplyAsync(
        Guid advisorId,
        Guid caseId,
        string? instruction,
        CancellationToken cancellationToken = default)
    {
        var caseRecord = await GetAdvisorCaseAsync(advisorId, caseId);
        var messages = await GetThreadAsync(caseRecord);
        if (messages.Count == 0)
            throw new ConflictException("There are no messages to reply to yet.");
        await LogAiContextReadAsync(advisorId, caseRecord, messages.Count, "reply draft");

        var result = await _aiService.SuggestReplyAsync(
            caseId,
            advisorId,
            caseRecord.SupportCategory.CategoryName,
            caseRecord.Subject?.SubjectCode ?? string.Empty,
            messages,
            instruction,
            cancellationToken);
        await _activityLogService.LogAsync(advisorId, "aiReplySuggested", $"Generated an AI reply draft for case {caseId}.");

        return new AiDraftResponse { AiRequestId = result.AiRequestId, DraftText = result.Response.Text };
    }

    public async Task<AiSummaryResponse> SummarizeThreadAsync(
        Guid advisorId,
        Guid caseId,
        CancellationToken cancellationToken = default)
    {
        var caseRecord = await GetAdvisorCaseAsync(advisorId, caseId);
        var messages = await GetThreadAsync(caseRecord);
        if (messages.Count == 0)
            throw new ConflictException("There are no messages to summarise yet.");
        await LogAiContextReadAsync(advisorId, caseRecord, messages.Count, "summary");

        var result = await _aiService.SummarizeThreadAsync(
            caseId,
            advisorId,
            caseRecord.SupportCategory.CategoryName,
            caseRecord.Subject?.SubjectCode ?? string.Empty,
            messages,
            cancellationToken);
        await _activityLogService.LogAsync(advisorId, "aiSummaryCreated", $"Generated an AI summary for case {caseId}.");

        return new AiSummaryResponse { AiRequestId = result.AiRequestId, SummaryText = result.Response.Text };
    }

    private async Task<Case> GetAdvisorCaseAsync(Guid advisorId, Guid caseId)
    {
        var caseRecord = await _caseRepository.GetByIdAsyncInclude(
            caseId,
            c => c.Student.Studentprofile,
            c => c.Advisor,
            c => c.SupportCategory,
            c => c.Subject)
            ?? throw new NotFoundException("Case not found.");

        if (caseRecord.AdvisorId != advisorId)
            throw new ForbiddenException("Only the case's current advisor can use AI assistance.");
        if (caseRecord.Status == "closed")
            throw new ConflictException("The case is closed.");

        return caseRecord;
    }

    private async Task<List<AiThreadMessage>> GetThreadAsync(Case caseRecord)
    {
        var messages = await _caseMessageRepository.SearchAsyncIncludeOrderBy(
            m => m.CaseId == caseRecord.CaseId,
            m => m.CreatedAt,
            true,
            m => m.Author);

        return messages
            .TakeLast(20)
            .Select(message => new AiThreadMessage(
                message.AuthorId == caseRecord.StudentId ? "Student" : "Advisor",
                AiTextRedactor.Redact(message.MessageText, caseRecord)))
            .ToList();
    }

    private Task LogAiContextReadAsync(Guid advisorId, Case caseRecord, int messageCount, string purpose)
    {
        return _accessGuardService.LogAccessAsync(
            advisorId,
            caseRecord.StudentId,
            null,
            caseRecord.SupportCategory.ConsentPurposeId,
            $"AI read {messageCount} shared thread messages for a {purpose} on case {caseRecord.CaseId}");
    }
}
