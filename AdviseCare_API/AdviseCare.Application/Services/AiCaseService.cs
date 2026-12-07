using AdviseCare.Application.Contracts.Requests.AiCase;
using AdviseCare.Application.Contracts.Responses.AiCase;
using AdviseCare.Application.DTOs;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Repository;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;

namespace AdviseCare.Application.Services
{
    // AI advisor as a backup (C5.3, was ES13): the Programme Head checks a waiting case against fixed suitability rules and may hand a
    // suitable one to the non-login AdviseCare AI account (CASES.advisorId), which then answers the student's messages in the thread
    // (CASEMESSAGES.origin = ai). The case goes back to the matching queue (stage pending, CASES.aiReturnedAt set, never to the AI again)
    // when the Programme Head hands it back, the student asks for a person, or the safety stop fires: crisis wording, the daily reply
    // limit, the provider failing or an invalid answer. The AI never changes a stage, refers, books meet-ups, writes notes or closes a case.
    public class AiCaseService : IAiCaseService
    {
        private const string ProgrammeHeadRole = "Programme Head";
        private const int MaxThreadMessages = 20;
        private const int MaxAiAttachmentBytes = AiThreadAttachment.MaxTotalBytes;
        // Wording that always needs a person (English and Vietnamese); kept in one place for the team to review
        private static readonly string[] CrisisTerms =
        {
            "suicide", "kill myself", "self harm", "self-harm", "hurt myself",
            "tự tử", "tự sát", "muốn chết", "tự làm đau", "làm hại bản thân"
        };
        // Wording that asks for a person instead of the AI (same as the "Ask for a person" button)
        private static readonly string[] AskForPersonTerms =
        {
            "ask for a person", "talk to a person", "speak to a person", "need a human",
            "human advisor", "gặp người thật", "muốn gặp tư vấn viên", "nói chuyện với người"
        };

        private readonly IGenericRepository<Case> _caseRepository;
        private readonly IGenericRepository<Account> _accountRepository;
        private readonly IGenericRepository<AccountRole> _accountRoleRepository;
        private readonly IGenericRepository<Airequest> _aiRequestRepository;
        private readonly IGenericRepository<Casemessage> _caseMessageRepository;
        private readonly IGenericRepository<Casemessageattachment> _attachmentRepository;
        private readonly IGenericRepository<Casestagehistory> _caseStageHistoryRepository;
        private readonly IGenericRepository<Emergencyaccessrequest> _emergencyAccessRepository;
        private readonly IGenericRepository<Externalreferral> _externalReferralRepository;
        private readonly IGenericRepository<Referral> _referralRepository;
        private readonly IGenericRepository<Takeonrequest> _takeOnRequestRepository;
        private readonly IAiService _aiService;
        private readonly IAccessGuardService _accessGuardService;
        private readonly IActivityLogService _activityLogService;
        private readonly INotificationService _notificationService;

        public AiCaseService(
            IGenericRepository<Case> caseRepository,
            IGenericRepository<Account> accountRepository,
            IGenericRepository<AccountRole> accountRoleRepository,
            IGenericRepository<Airequest> aiRequestRepository,
            IGenericRepository<Casemessage> caseMessageRepository,
            IGenericRepository<Casemessageattachment> attachmentRepository,
            IGenericRepository<Casestagehistory> caseStageHistoryRepository,
            IGenericRepository<Emergencyaccessrequest> emergencyAccessRepository,
            IGenericRepository<Externalreferral> externalReferralRepository,
            IGenericRepository<Referral> referralRepository,
            IGenericRepository<Takeonrequest> takeOnRequestRepository,
            IAiService aiService,
            IAccessGuardService accessGuardService,
            IActivityLogService activityLogService,
            INotificationService notificationService)
        {
            _caseRepository = caseRepository;
            _accountRepository = accountRepository;
            _accountRoleRepository = accountRoleRepository;
            _aiRequestRepository = aiRequestRepository;
            _caseMessageRepository = caseMessageRepository;
            _attachmentRepository = attachmentRepository;
            _caseStageHistoryRepository = caseStageHistoryRepository;
            _emergencyAccessRepository = emergencyAccessRepository;
            _externalReferralRepository = externalReferralRepository;
            _referralRepository = referralRepository;
            _takeOnRequestRepository = takeOnRequestRepository;
            _aiService = aiService;
            _accessGuardService = accessGuardService;
            _activityLogService = activityLogService;
            _notificationService = notificationService;
        }

        // Get all open Cases handled by AdviseCare AI, newest first
        public async Task<IEnumerable<GetAllAiCaseResponse>> GetAll()
        {
            var cases = await _caseRepository.SearchAsyncIncludeOrderBy(
                c => c.AdvisorId == AiSystemAccount.AccountId && c.Status != "closed",
                c => c.OpenedAt,
                false,
                c => c.Student,
                c => c.SupportCategory);

            return cases.Select(c => new GetAllAiCaseResponse
            {
                CaseId = c.CaseId,
                StudentId = c.StudentId,
                CategoryName = c.SupportCategory?.CategoryName ?? string.Empty,
                RequestReason = c.RequestReason,
                StudentFullName = c.Student?.FullName ?? string.Empty,
                OpenedAt = c.OpenedAt,
                CurrentStage = c.CurrentStage
            });
        }

        // Get the AI suitability of a Case: every rule with its result (the thread is scanned for crisis wording, so the read is logged)
        public async Task<GetAiCaseSuitabilityResponse> GetSuitabilityAsync(Guid ProgrammeHeadId, Guid CaseId)
        {
            var caseRecord = await GetCaseAsync(CaseId);
            var now = DateTime.UtcNow;
            var messages = await _caseMessageRepository.SearchAsync(m => m.CaseId == CaseId);
            var hasCrisisContent = ContainsCrisisContent(caseRecord.RequestReason) || messages.Any(m => ContainsCrisisContent(m.MessageText));
            var hasEmergencyAccess = await _emergencyAccessRepository.ExistsAsync(r =>
                r.StudentId == caseRecord.StudentId && r.Status == "approved" && r.ScopeExpiresAt > now);
            var hasExternalReferral = await _externalReferralRepository.ExistsAsync(r => r.CaseId == CaseId && r.Status != "closed");
            var hasPendingReferral = await _referralRepository.ExistsAsync(r => r.CaseId == CaseId && r.Status == "pending");
            var hasPendingTakeOn = await _takeOnRequestRepository.ExistsAsync(r => r.CaseId == CaseId && r.Status == "pending");

            var rules = new List<AiCaseSuitabilityRuleResponse>
            {
                Rule("providerConfigured", _aiService.IsConfigured, "The AI provider is not configured."),
                Rule("caseOpen", caseRecord.Status == "open", "Only open cases can be handed to the AI."),
                Rule("caseUnassigned", caseRecord.AdvisorId == null, "The case is already assigned to a person."),
                Rule("academicCategory", caseRecord.SupportCategory.SupportType == "academic" && caseRecord.SupportCategory.IsAiEligible,
                    "This support category is not enabled for AI handling."),
                Rule("notHighPriority", caseRecord.Priority != "high" && caseRecord.Priority != "urgent" &&
                    caseRecord.Severity != "high" && caseRecord.Severity != "critical",
                    "High or urgent cases must be handled by a person."),
                Rule("noCrisisContent", !hasCrisisContent, "The case contains language that requires a person."),
                Rule("noEmergencyAccess", !hasEmergencyAccess, "The student has active emergency access."),
                Rule("noExternalReferral", !hasExternalReferral, "The case has an open external referral."),
                Rule("noInternalReferral", !hasPendingReferral, "The case has a pending internal referral."),
                Rule("noPendingTakeOn", !hasPendingTakeOn, "An advisor is already waiting to take this case."),
                Rule("notPreviouslyReturned", caseRecord.AiReturnedAt == null, "This case was already returned from AI handling.")
            };

            await _accessGuardService.LogAccessAsync(
                ProgrammeHeadId,
                caseRecord.StudentId,
                null,
                caseRecord.SupportCategory.ConsentPurposeId,
                $"AI suitability and safety check on case {CaseId}");
            await _activityLogService.LogAsync(ProgrammeHeadId, "aiSuitabilityChecked",
                $"Checked AI suitability for case {CaseId}: {rules.Count(r => r.Passed)}/{rules.Count} rules passed");

            return new GetAiCaseSuitabilityResponse
            {
                CaseId = CaseId,
                Rules = rules,
                IsSuitable = rules.All(r => r.Passed)
            };
        }

        // Assign a suitable Case to AdviseCare AI (stage assigned); pending take-on requests are cancelled like a normal assignment
        public async Task<AssignAiCaseResponse> AssignAsync(Guid ProgrammeHeadId, Guid CaseId, AssignAiCaseRequest request)
        {
            var suitability = await GetSuitabilityAsync(ProgrammeHeadId, CaseId);
            if (!suitability.IsSuitable)
                throw new ConflictException($"This case is not suitable for AI: {string.Join(" ", suitability.Rules.Where(r => !r.Passed).Select(r => r.Reason))}");

            var caseRecord = await GetCaseAsync(CaseId);
            var aiAccount = await _accountRepository.GetByIdAsync(AiSystemAccount.AccountId);
            if (aiAccount == null || !aiAccount.IsSystem)
                throw new ConflictException("The AdviseCare AI account is missing; run the database script.");

            var now = DateTime.UtcNow;
            var reason = string.IsNullOrWhiteSpace(request.Note) ? "Handed over to AdviseCare AI by the Programme Head." : request.Note.Trim();
            var fromStage = caseRecord.CurrentStage;
            caseRecord.AdvisorId = AiSystemAccount.AccountId;
            caseRecord.Advisor = aiAccount;
            caseRecord.CurrentStage = "assigned";
            caseRecord.AiReturnedAt = null;
            _caseRepository.PrepareUpdate(caseRecord);
            AddStageHistory(caseRecord.CaseId, ProgrammeHeadId, fromStage, "assigned", reason, now);

            var pendingRequests = await _takeOnRequestRepository.SearchAsync(r => r.CaseId == CaseId && r.Status == "pending");
            foreach (var pendingRequest in pendingRequests)
            {
                pendingRequest.Status = "cancelled";
                pendingRequest.DecidedBy = ProgrammeHeadId;
                pendingRequest.DecidedAt = now;
                _takeOnRequestRepository.PrepareUpdate(pendingRequest);
            }
            await _caseRepository.SaveAsync();

            await _activityLogService.LogAsync(ProgrammeHeadId, "caseAssignedToAi", $"Assigned case {CaseId} to AdviseCare AI");
            await _notificationService.NotifyAsync(caseRecord.StudentId, "AdviseCare AI is handling your case",
                "Your academic support case has been handed to AdviseCare AI. You can ask for a person at any time.",
                $"/cases/{CaseId}");
            await NotifyProgrammeHeadsAsync("Case handed to AdviseCare AI", $"Case {CaseId} is now being handled by AdviseCare AI.");

            return new AssignAiCaseResponse
            {
                CaseId = caseRecord.CaseId,
                AdvisorId = AiSystemAccount.AccountId,
                AdvisorFullName = AiSystemAccount.FullName,
                CurrentStage = caseRecord.CurrentStage
            };
        }

        // Return an AI-handled Case to the matching queue (Programme Head, reason required)
        public async Task<ReturnAiCaseResponse> ReturnAsync(Guid ProgrammeHeadId, Guid CaseId, ReturnAiCaseRequest request)
        {
            var reason = request.Reason?.Trim() ?? string.Empty;
            if (reason.Length == 0)
                throw new ValidationException("A reason is required to return the case to a person.");

            return await ReturnToQueueAsync(CaseId, ProgrammeHeadId, reason, "caseReturnedToHuman");
        }

        // Ask for a person: the student of an AI-handled Case returns it to the matching queue
        public async Task<ReturnAiCaseResponse> AskForPersonAsync(Guid StudentId, Guid CaseId)
        {
            var caseRecord = await GetCaseAsync(CaseId);
            if (caseRecord.StudentId != StudentId)
                throw new NotFoundException("Case not found.");

            return await ReturnToQueueAsync(CaseId, StudentId, "The student asked for a person.", "studentAskedForPerson");
        }

        // Answer a student's message on an AI-handled Case (called by CaseMessageService after the message is saved), or stop for safety
        public async Task HandleStudentMessageAsync(
            Guid CaseId,
            string StudentMessage,
            Guid? StudentMessageId = null,
            bool AiAttachmentConsent = false)
        {
            var caseRecord = await GetCaseAsync(CaseId);
            if (caseRecord.AdvisorId != AiSystemAccount.AccountId || caseRecord.Status == "closed")
                return;

            await _accessGuardService.LogAccessAsync(
                AiSystemAccount.AccountId,
                caseRecord.StudentId,
                null,
                caseRecord.SupportCategory.ConsentPurposeId,
                $"AdviseCare AI safety check and reply on case {CaseId}");

            if (ContainsCrisisContent(StudentMessage))
            {
                await BlockAndReturnAsync(CaseId, "Safety stop: the student's message requires a human advisor.");
                return;
            }
            if (AskForPersonTerms.Any(term => StudentMessage.Contains(term, StringComparison.OrdinalIgnoreCase)))
            {
                await ReturnToQueueAsync(CaseId, caseRecord.StudentId, "The student asked for a person.", "studentAskedForPerson");
                return;
            }

            var dayStart = DateTime.UtcNow.Date;
            var repliesToday = await _aiRequestRepository.CountAsync(r =>
                r.CaseId == CaseId && r.Purpose == "aiReply" && r.Status == "succeeded" && r.CreatedAt >= dayStart);
            if (repliesToday >= _aiService.MaxAiRepliesPerCasePerDay)
            {
                await BlockAndReturnAsync(CaseId, "Safety stop: the daily AI reply limit was reached.");
                return;
            }

            AiCallResult result;
            try
            {
                result = await _aiService.AnswerAsAdvisorAsync(
                    CaseId,
                    await GetThreadInputAsync(caseRecord, StudentMessageId, AiAttachmentConsent));
            }
            catch (ServiceUnavailableException)
            {
                await BlockAndReturnAsync(CaseId, "AdviseCare AI was temporarily unavailable; the case was returned to the human queue.");
                return;
            }

            var aiRequest = await _aiRequestRepository.GetByIdAsync(result.AiRequestId)
                ?? throw new NotFoundException("AI request not found.");
            var reply = result.Text.Trim();
            if (reply.Length == 0 || reply.Length > 1000)
            {
                aiRequest.Status = "failed";
                aiRequest.ErrorMessage = "The generated reply was empty or longer than 1000 characters.";
                _aiRequestRepository.PrepareUpdate(aiRequest);
                await _aiRequestRepository.SaveAsync();
                await BlockAndReturnAsync(CaseId, "Safety stop: the AI could not produce a valid reply.");
                return;
            }

            var message = new Casemessage
            {
                CaseMessageId = Guid.NewGuid(),
                AuthorId = AiSystemAccount.AccountId,
                CaseId = CaseId,
                MessageText = reply,
                Origin = "ai",
                CreatedAt = DateTime.UtcNow
            };
            _caseMessageRepository.PrepareCreate(message);
            // The navigation makes EF insert the message before it updates the AI request that points to it
            aiRequest.CaseMessageId = message.CaseMessageId;
            aiRequest.CaseMessage = message;
            _aiRequestRepository.PrepareUpdate(aiRequest);
            await _caseMessageRepository.SaveAsync();

            await _activityLogService.LogAsync(AiSystemAccount.AccountId, "aiReplyPosted", $"AdviseCare AI replied on case {CaseId}");
            await _notificationService.NotifyAsync(caseRecord.StudentId, "New reply from AdviseCare AI",
                "AdviseCare AI replied to your support case. You can ask for a person at any time.",
                $"/cases/{CaseId}");
        }

        // Helper: the case with the student, advisor, category and subject
        private async Task<Case> GetCaseAsync(Guid CaseId)
        {
            return await _caseRepository.GetByIdAsyncInclude(
                       CaseId,
                       c => c.Student.Studentprofile,
                       c => c.Advisor,
                       c => c.SupportCategory,
                       c => c.Subject)
                   ?? throw new NotFoundException("Case not found.");
        }

        // Helper: the student's request and the last messages, redacted, for the AI advisor
        private async Task<AiThreadInput> GetThreadInputAsync(Case CaseRecord, Guid? StudentMessageId, bool AiAttachmentConsent)
        {
            var messages = await _caseMessageRepository.SearchAsyncOrderBy(m => m.CaseId == CaseRecord.CaseId, m => m.CreatedAt, true);
            var input = new AiThreadInput
            {
                CategoryName = CaseRecord.SupportCategory.CategoryName,
                SubjectCode = CaseRecord.Subject?.SubjectCode ?? string.Empty
            };
            input.Messages.Add(new AiThreadMessage { Author = "Student (original request)", Text = AiTextRedactor.Redact(CaseRecord.RequestReason, CaseRecord) });
            input.Messages.AddRange(messages
                .TakeLast(MaxThreadMessages)
                .Select(m => new AiThreadMessage
                {
                    Author = m.Origin == "ai" ? "AI" : m.AuthorId == CaseRecord.StudentId ? "Student" : "Advisor",
                    Text = AiTextRedactor.Redact(m.MessageText, CaseRecord)
                }));

            if (AiAttachmentConsent)
            {
                if (!StudentMessageId.HasValue)
                    throw new ValidationException("A student message is required to include consented AI attachments.");

                var attachments = await _attachmentRepository.SearchAsync(a =>
                    a.CaseMessageId == StudentMessageId.Value &&
                    a.UploadedBy == CaseRecord.StudentId &&
                    a.CaseMessage.CaseId == CaseRecord.CaseId &&
                    a.CaseMessage.AuthorId == CaseRecord.StudentId);
                var totalBytes = attachments.Sum(a => (long)a.FileSize);
                if (attachments.Count == 0)
                    throw new ValidationException("Select at least one attachment before consenting to AI analysis.");
                if (totalBytes > MaxAiAttachmentBytes)
                    throw new ValidationException("Selected attachments exceed the 10 MB limit for AI analysis.");

                input.Attachments = attachments.Select(a => new AiThreadAttachment
                {
                    FileName = AiTextRedactor.Redact(a.FileName, CaseRecord),
                    ContentType = a.ContentType,
                    Content = a.FileContent
                }).ToList();
            }

            return input;
        }

        // Helper: return an AI-handled case to the matching queue (no advisor, stage pending, aiReturnedAt set) and tell everyone
        private async Task<ReturnAiCaseResponse> ReturnToQueueAsync(Guid CaseId, Guid ActorId, string Reason, string ActivityType)
        {
            var caseRecord = await GetCaseAsync(CaseId);
            if (caseRecord.AdvisorId != AiSystemAccount.AccountId)
                throw new ConflictException("This case is not currently assigned to AdviseCare AI.");

            var now = DateTime.UtcNow;
            var fromStage = caseRecord.CurrentStage;
            caseRecord.AdvisorId = null;
            caseRecord.Advisor = null;
            caseRecord.CurrentStage = "pending";
            caseRecord.AiReturnedAt = now;
            _caseRepository.PrepareUpdate(caseRecord);
            AddStageHistory(caseRecord.CaseId, ActorId, fromStage, "pending", Reason, now);
            await _caseRepository.SaveAsync();

            if (ActivityType != "caseReturnedToHuman")
                await _activityLogService.LogAsync(ActorId, ActivityType, $"Returned case {CaseId} to the human queue: {Reason}");
            await _activityLogService.LogAsync(ActorId, "caseReturnedToHuman", $"Returned case {CaseId} to the human queue: {Reason}");
            await _notificationService.NotifyAsync(caseRecord.StudentId, "A person will follow up",
                "Your case has been returned to the human advisor queue. The Programme Head will arrange help.",
                $"/cases/{CaseId}");
            await NotifyProgrammeHeadsAsync("Case returned to the human queue", $"Case {CaseId} was returned: {Reason}");

            return new ReturnAiCaseResponse
            {
                CaseId = caseRecord.CaseId,
                Reason = Reason,
                AiReturnedAt = caseRecord.AiReturnedAt,
                CurrentStage = caseRecord.CurrentStage
            };
        }

        // Helper: the safety stop: log it and return the case to the matching queue
        private async Task BlockAndReturnAsync(Guid CaseId, string Reason)
        {
            await _activityLogService.LogAsync(AiSystemAccount.AccountId, "aiReplyBlocked", $"AdviseCare AI stopped replying on case {CaseId}: {Reason}");
            await ReturnToQueueAsync(CaseId, AiSystemAccount.AccountId, Reason, "caseReturnedToHuman");
        }

        // Helper: notify every active Programme Head (the link opens the matching queue)
        private async Task NotifyProgrammeHeadsAsync(string Title, string Message)
        {
            var programmeHeads = await _accountRoleRepository.SearchAsyncInclude(
                ar => ar.Role.RoleName == ProgrammeHeadRole && ar.Account.Status == "active" && !ar.Account.IsSystem,
                ar => ar.Account,
                ar => ar.Role);
            foreach (var accountId in programmeHeads.Select(ar => ar.AccountId).Distinct())
                await _notificationService.NotifyAsync(accountId, Title, Message, "/head/matching");
        }

        // Helper: stage the stage-history row of a stage change
        private void AddStageHistory(Guid CaseId, Guid ChangedBy, string FromStage, string ToStage, string Reason, DateTime ChangedAt)
        {
            _caseStageHistoryRepository.PrepareCreate(new Casestagehistory
            {
                CaseStageHistoryId = Guid.NewGuid(),
                CaseId = CaseId,
                ChangedBy = ChangedBy,
                FromStage = FromStage,
                ToStage = ToStage,
                Reason = Reason,
                ChangedAt = ChangedAt
            });
        }

        // Helper: whether a text holds crisis wording
        private static bool ContainsCrisisContent(string? Text)
        {
            return !string.IsNullOrWhiteSpace(Text) && CrisisTerms.Any(term => Text.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        // Helper: one suitability rule (the reason is shown only when it failed)
        private static AiCaseSuitabilityRuleResponse Rule(string Name, bool Passed, string Reason)
        {
            return new AiCaseSuitabilityRuleResponse
            {
                Name = Name,
                Reason = Passed ? string.Empty : Reason,
                Passed = Passed
            };
        }
    }
}
