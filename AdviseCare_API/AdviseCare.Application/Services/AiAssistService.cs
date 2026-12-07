using AdviseCare.Application.Contracts.Requests.AiAssist;
using AdviseCare.Application.Contracts.Responses.AiAssist;
using AdviseCare.Application.DTOs;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Repository;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;

namespace AdviseCare.Application.Services
{
    // AI help in the case thread (C5.2, was ES8): the case's current advisor asks for a reply draft or a summary of the thread.
    // Nothing is posted or saved: the advisor edits the draft and sends it as their own message (marked aiAssisted through
    // POST /api/CaseMessages with the aiRequestId). The AI gets the redacted thread only (no data attribute values, no files);
    // the read is written to ACCESSLOGS like a staff read, and every call to AIREQUESTS.
    public class AiAssistService : IAiAssistService
    {
        private const int MaxThreadMessages = 20;

        private readonly IGenericRepository<Case> _caseRepository;
        private readonly IGenericRepository<Casemessage> _caseMessageRepository;
        private readonly IAiService _aiService;
        private readonly IAccessGuardService _accessGuardService;
        private readonly IActivityLogService _activityLogService;

        public AiAssistService(
            IGenericRepository<Case> caseRepository,
            IGenericRepository<Casemessage> caseMessageRepository,
            IAiService aiService,
            IAccessGuardService accessGuardService,
            IActivityLogService activityLogService)
        {
            _caseRepository = caseRepository;
            _caseMessageRepository = caseMessageRepository;
            _aiService = aiService;
            _accessGuardService = accessGuardService;
            _activityLogService = activityLogService;
        }

        // Suggest a reply: an AI draft for the case's current advisor to edit and send
        public async Task<SuggestReplyAiAssistResponse> SuggestReplyAsync(Guid AdvisorId, SuggestReplyAiAssistRequest request)
        {
            var caseRecord = await GetAdvisorCaseAsync(AdvisorId, request.CaseId);
            var input = await GetThreadInputAsync(caseRecord);
            if (input.Messages.Count == 0)
                throw new ConflictException("There are no messages to reply to yet.");
            await LogThreadReadAsync(AdvisorId, caseRecord, input.Messages.Count, "reply draft");

            var result = await _aiService.SuggestReplyAsync(caseRecord.CaseId, AdvisorId, input, request.Instruction?.Trim() ?? string.Empty);
            await _activityLogService.LogAsync(AdvisorId, "aiReplySuggested", $"Asked AdviseCare AI for a reply draft on case {caseRecord.CaseId}");

            return new SuggestReplyAiAssistResponse
            {
                AiRequestId = result.AiRequestId,
                DraftText = result.Text
            };
        }

        // Summarize the thread for the case's current advisor only
        public async Task<SummarizeAiAssistResponse> SummarizeAsync(Guid AdvisorId, SummarizeAiAssistRequest request)
        {
            var caseRecord = await GetAdvisorCaseAsync(AdvisorId, request.CaseId);
            var input = await GetThreadInputAsync(caseRecord);
            if (input.Messages.Count == 0)
                throw new ConflictException("There are no messages to summarise yet.");
            await LogThreadReadAsync(AdvisorId, caseRecord, input.Messages.Count, "summary");

            var result = await _aiService.SummarizeAsync(caseRecord.CaseId, AdvisorId, input);
            await _activityLogService.LogAsync(AdvisorId, "aiSummaryCreated", $"Asked AdviseCare AI for a thread summary on case {caseRecord.CaseId}");

            return new SummarizeAiAssistResponse
            {
                AiRequestId = result.AiRequestId,
                SummaryText = result.Text
            };
        }

        // Helper: the case, which must be open and handled by this advisor
        private async Task<Case> GetAdvisorCaseAsync(Guid AdvisorId, Guid CaseId)
        {
            var caseRecord = await _caseRepository.GetByIdAsyncInclude(
                CaseId,
                c => c.Student.Studentprofile,
                c => c.Advisor,
                c => c.SupportCategory,
                c => c.Subject)
                ?? throw new NotFoundException("Case not found.");

            if (caseRecord.AdvisorId != AdvisorId)
                throw new ForbiddenException("Only the case's current advisor can use AI help.");
            if (caseRecord.Status == "closed")
                throw new ConflictException("The case is closed.");
            if (CaseService.IsAwaitingStudent(caseRecord))
                throw new ConflictException("The student has not accepted this case yet.");

            return caseRecord;
        }

        // Helper: the last messages of the thread, redacted, with the authors reduced to Student / Advisor / AI
        private async Task<AiThreadInput> GetThreadInputAsync(Case CaseRecord)
        {
            var messages = await _caseMessageRepository.SearchAsyncOrderBy(m => m.CaseId == CaseRecord.CaseId, m => m.CreatedAt, true);

            return new AiThreadInput
            {
                CategoryName = CaseRecord.SupportCategory.CategoryName,
                SubjectCode = CaseRecord.Subject?.SubjectCode ?? string.Empty,
                Messages = messages
                    .TakeLast(MaxThreadMessages)
                    .Select(m => new AiThreadMessage
                    {
                        Author = m.Origin == "ai" ? "AI" : m.AuthorId == CaseRecord.StudentId ? "Student" : "Advisor",
                        Text = AiTextRedactor.Redact(m.MessageText, CaseRecord)
                    })
                    .ToList()
            };
        }

        // Helper: write the AI read of the thread to ACCESSLOGS, like a staff read under the case's purpose
        private Task LogThreadReadAsync(Guid AdvisorId, Case CaseRecord, int MessageCount, string Purpose)
        {
            return _accessGuardService.LogAccessAsync(
                AdvisorId,
                CaseRecord.StudentId,
                null,
                CaseRecord.SupportCategory.ConsentPurposeId,
                $"AdviseCare AI read {MessageCount} thread messages for a {Purpose} on case {CaseRecord.CaseId}");
        }
    }
}
