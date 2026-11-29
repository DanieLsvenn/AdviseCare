using AdviseCare.Application.Contracts.Responses.Ai;
using AdviseCare.Application.DTOs;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Repository;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;

namespace AdviseCare.Application.Services;

public sealed class AiCaseService : IAiCaseService
{
    private const string ProgrammeHeadRole = "Programme Head";
    private const int MaxThreadMessages = 20;
    private static readonly string[] CrisisTerms =
    {
        "suicide", "kill myself", "self harm", "self-harm", "hurt myself",
        "tự tử", "tự sát", "muốn chết", "tự làm đau", "làm hại bản thân"
    };
    private static readonly string[] AskForPersonTerms =
    {
        "ask for a person", "talk to a person", "speak to a person", "need a human",
        "human advisor", "gặp người thật", "muốn gặp tư vấn viên", "nói chuyện với người"
    };

    private readonly IGenericRepository<Case> _caseRepository;
    private readonly IGenericRepository<Account> _accountRepository;
    private readonly IGenericRepository<Casestagehistory> _caseStageHistoryRepository;
    private readonly IGenericRepository<Casemessage> _caseMessageRepository;
    private readonly IGenericRepository<AiRequest> _aiRequestRepository;
    private readonly IGenericRepository<Takeonrequest> _takeOnRequestRepository;
    private readonly IGenericRepository<Referral> _referralRepository;
    private readonly IGenericRepository<Externalreferral> _externalReferralRepository;
    private readonly IGenericRepository<Emergencyaccessrequest> _emergencyAccessRepository;
    private readonly IGenericRepository<AccountRole> _accountRoleRepository;
    private readonly IAiService _aiService;
    private readonly IAccessGuardService _accessGuardService;
    private readonly IActivityLogService _activityLogService;
    private readonly INotificationService _notificationService;

    public AiCaseService(
        IGenericRepository<Case> caseRepository,
        IGenericRepository<Account> accountRepository,
        IGenericRepository<Casestagehistory> caseStageHistoryRepository,
        IGenericRepository<Casemessage> caseMessageRepository,
        IGenericRepository<AiRequest> aiRequestRepository,
        IGenericRepository<Takeonrequest> takeOnRequestRepository,
        IGenericRepository<Referral> referralRepository,
        IGenericRepository<Externalreferral> externalReferralRepository,
        IGenericRepository<Emergencyaccessrequest> emergencyAccessRepository,
        IGenericRepository<AccountRole> accountRoleRepository,
        IAiService aiService,
        IAccessGuardService accessGuardService,
        IActivityLogService activityLogService,
        INotificationService notificationService)
    {
        _caseRepository = caseRepository;
        _accountRepository = accountRepository;
        _caseStageHistoryRepository = caseStageHistoryRepository;
        _caseMessageRepository = caseMessageRepository;
        _aiRequestRepository = aiRequestRepository;
        _takeOnRequestRepository = takeOnRequestRepository;
        _referralRepository = referralRepository;
        _externalReferralRepository = externalReferralRepository;
        _emergencyAccessRepository = emergencyAccessRepository;
        _accountRoleRepository = accountRoleRepository;
        _aiService = aiService;
        _accessGuardService = accessGuardService;
        _activityLogService = activityLogService;
        _notificationService = notificationService;
    }

    public async Task<AiSuitabilityResponse> GetSuitabilityAsync(Guid programmeHeadId, Guid caseId)
    {
        var caseRecord = await GetCaseAsync(caseId);
        var now = DateTime.UtcNow;
        var hasCrisisContent = ContainsCrisisContent(caseRecord.RequestReason);
        var messages = await _caseMessageRepository.SearchAsync(m => m.CaseId == caseId);
        hasCrisisContent |= messages.Any(m => ContainsCrisisContent(m.MessageText));
        var activeEmergencyAccess = await _emergencyAccessRepository.ExistsAsync(request =>
            request.StudentId == caseRecord.StudentId &&
            request.Status == "approved" &&
            request.ScopeExpiresAt > now);
        var openExternalReferral = await _externalReferralRepository.ExistsAsync(referral =>
            referral.CaseId == caseId && referral.Status != "closed");
        var openInternalReferral = await _referralRepository.ExistsAsync(referral =>
            referral.CaseId == caseId && referral.Status == "pending");

        var rules = new List<AiSuitabilityRuleResponse>
        {
            Rule("providerConfigured", _aiService.IsConfigured, "The AI provider is not configured."),
            Rule("caseOpen", caseRecord.Status == "open", "Only open cases can be handed to the AI."),
            Rule("caseUnassigned", caseRecord.AdvisorId == null,
                "The case is already assigned to a person."),
            Rule("academicCategory", caseRecord.SupportCategory.SupportType == "academic" && caseRecord.SupportCategory.IsAiEligible,
                "This support category is not enabled for AI handling."),
            Rule("notHighPriority", caseRecord.Priority != "high" && caseRecord.Priority != "urgent" &&
                caseRecord.Severity != "high" && caseRecord.Severity != "critical",
                "High or urgent cases must be handled by a person."),
            Rule("noCrisisContent", !hasCrisisContent, "The case contains language that requires a person."),
            Rule("noEmergencyAccess", !activeEmergencyAccess, "The student has active emergency access."),
            Rule("noExternalReferral", !openExternalReferral, "The case has an open external referral."),
            Rule("noInternalReferral", !openInternalReferral, "The case has a pending internal referral."),
            Rule("noPendingTakeOn", !await _takeOnRequestRepository.ExistsAsync(request =>
                request.CaseId == caseId && request.Status == "pending"),
                "An advisor is already waiting to take this case."),
            Rule("notPreviouslyReturned", caseRecord.AiReturnedAt == null,
                "This case was already returned from AI handling.")
        };

        await _accessGuardService.LogAccessAsync(
            programmeHeadId,
            caseRecord.StudentId,
            null,
            caseRecord.SupportCategory.ConsentPurposeId,
            $"AI suitability and safety check on case {caseId}");
        await _activityLogService.LogAsync(programmeHeadId, "aiSuitabilityChecked",
            $"Checked AI suitability for case {caseId}: {rules.Count(rule => rule.Passed)}/{rules.Count} checks passed");

        return new AiSuitabilityResponse
        {
            IsSuitable = rules.All(rule => rule.Passed),
            Rules = rules
        };
    }

    public async Task AssignToAiAsync(Guid programmeHeadId, Guid caseId, string? note)
    {
        var suitability = await GetSuitabilityAsync(programmeHeadId, caseId);
        if (!suitability.IsSuitable)
            throw new ConflictException($"This case is not suitable for AI: {string.Join(" ", suitability.Rules.Where(rule => !rule.Passed).Select(rule => rule.Reason))}");

        var caseRecord = await GetCaseAsync(caseId);
        var aiAccount = await _accountRepository.GetByIdAsync(AiSystemAccount.AccountId)
            ?? throw new InvalidOperationException("The AdviseCare AI system account has not been seeded.");
        if (!aiAccount.IsSystem)
            throw new InvalidOperationException("The configured AI account is not marked as a system account.");

        var now = DateTime.UtcNow;
        var reason = string.IsNullOrWhiteSpace(note) ? "Handed over to AdviseCare AI by the Programme Head." : note.Trim();
        var fromStage = caseRecord.CurrentStage;
        caseRecord.AdvisorId = AiSystemAccount.AccountId;
        caseRecord.Advisor = aiAccount;
        caseRecord.CurrentStage = "assigned";
        caseRecord.AiReturnedAt = null;
        _caseRepository.PrepareUpdate(caseRecord);
        AddStageHistory(caseRecord, programmeHeadId, fromStage, "assigned", reason, now);

        var pendingRequests = await _takeOnRequestRepository.SearchAsync(request =>
            request.CaseId == caseId && request.Status == "pending");
        foreach (var request in pendingRequests)
        {
            request.Status = "cancelled";
            request.DecidedBy = programmeHeadId;
            request.DecidedAt = now;
            _takeOnRequestRepository.PrepareUpdate(request);
        }
        await _caseRepository.SaveAsync();

        await _activityLogService.LogAsync(programmeHeadId, "caseAssignedToAi",
            $"Assigned case {caseId} to AdviseCare AI");
        await _notificationService.NotifyAsync(caseRecord.StudentId, "AdviseCare AI is handling your case",
            "Your academic support case has been handed to AdviseCare AI. You can ask for a person at any time.",
            $"/cases/{caseId}");
        await NotifyProgrammeHeadsAsync(caseId, "Case handed to AdviseCare AI",
            $"Case {caseId} is now being handled by AdviseCare AI.");
    }

    public async Task ReturnToHumanAsync(Guid programmeHeadId, Guid caseId, string reason)
    {
        var normalizedReason = reason?.Trim() ?? string.Empty;
        if (normalizedReason.Length == 0)
            throw new Application.Exceptions.ValidationException("A reason is required to return the case to a person.");

        await ReturnToHumanInternalAsync(caseId, programmeHeadId, normalizedReason, "caseReturnedToHuman");
    }

    public async Task AskForPersonAsync(Guid studentId, Guid caseId)
    {
        var caseRecord = await GetCaseAsync(caseId);
        if (caseRecord.StudentId != studentId)
            throw new NotFoundException("Case not found.");
        await ReturnToHumanInternalAsync(caseId, studentId, "The student asked for a person.", "studentAskedForPerson");
    }

    public async Task<List<AiHandledCaseResponse>> GetAiHandledCasesAsync()
    {
        var cases = await _caseRepository.SearchAsyncIncludeOrderBy(
            caseRecord => caseRecord.AdvisorId == AiSystemAccount.AccountId && caseRecord.Status == "open",
            caseRecord => caseRecord.OpenedAt,
            false,
            caseRecord => caseRecord.Student,
            caseRecord => caseRecord.SupportCategory);

        return cases.Select(caseRecord => new AiHandledCaseResponse
        {
            CaseId = caseRecord.CaseId,
            StudentName = caseRecord.Student?.FullName ?? string.Empty,
            CategoryName = caseRecord.SupportCategory?.CategoryName ?? string.Empty,
            RequestReason = caseRecord.RequestReason,
            OpenedAt = caseRecord.OpenedAt
        }).ToList();
    }

    public async Task HandleStudentMessageAsync(Guid caseId, string studentMessage)
    {
        var caseRecord = await GetCaseAsync(caseId);
        if (caseRecord.AdvisorId != AiSystemAccount.AccountId || caseRecord.Status != "open")
            return;

        await _accessGuardService.LogAccessAsync(
            AiSystemAccount.AccountId,
            caseRecord.StudentId,
            null,
            caseRecord.SupportCategory.ConsentPurposeId,
            $"AI safety check and response preparation on case {caseId}");

        if (ContainsCrisisContent(studentMessage))
        {
            await BlockAndReturnAsync(caseId, "Safety stop: the student's message requires a human advisor.");
            return;
        }
        if (AskForPersonTerms.Any(term => studentMessage.Contains(term, StringComparison.OrdinalIgnoreCase)))
        {
            await ReturnToHumanInternalAsync(caseId, caseRecord.StudentId,
                "The student asked for a person.", "studentAskedForPerson");
            return;
        }

        var dayStart = DateTime.UtcNow.Date;
        var successfulReplies = await _aiRequestRepository.CountAsync(request =>
            request.CaseId == caseId &&
            request.Purpose == "aiReply" &&
            request.Status == "succeeded" &&
            request.CreatedAt >= dayStart);
        if (successfulReplies >= _aiService.MaxAiRepliesPerCasePerDay)
        {
            await BlockAndReturnAsync(caseId, "Safety stop: the daily AI reply limit was reached.");
            return;
        }

        var messages = await _caseMessageRepository.SearchAsyncIncludeOrderBy(
            message => message.CaseId == caseId,
            message => message.CreatedAt,
            true,
            message => message.Author);
        var context = new List<AiThreadMessage>
        {
            new("Student's original request", AiTextRedactor.Redact(caseRecord.RequestReason, caseRecord))
        };
        context.AddRange(messages
            .TakeLast(MaxThreadMessages)
            .Select(message => new AiThreadMessage(
                message.AuthorId == caseRecord.StudentId ? "Student" : "Advisor",
                AiTextRedactor.Redact(message.MessageText, caseRecord))));
        AiCallResult result;
        try
        {
            result = await _aiService.AnswerAsAdvisorAsync(
                caseId,
                AiSystemAccount.AccountId,
                caseRecord.SupportCategory.CategoryName,
                caseRecord.Subject?.SubjectName ?? string.Empty,
                context);
        }
        catch (ServiceUnavailableException)
        {
            await BlockAndReturnAsync(caseId, "Safety stop: AdviseCare AI was temporarily unavailable.");
            return;
        }

        var reply = result.Response.Text.Trim();
        if (reply.Length == 0 || reply.Length > 1000)
        {
            var invalidRequest = await _aiRequestRepository.GetByIdAsync(result.AiRequestId)
                ?? throw new InvalidOperationException("The AI request record was not found.");
            invalidRequest.Status = "failed";
            invalidRequest.ErrorMessage = "The generated reply was empty or exceeded the message length limit.";
            _aiRequestRepository.PrepareUpdate(invalidRequest);
            await _aiRequestRepository.SaveAsync();
            await BlockAndReturnAsync(caseId, "Safety stop: the AI could not produce a valid reply.");
            return;
        }

        var aiRequest = await _aiRequestRepository.GetByIdAsync(result.AiRequestId)
            ?? throw new InvalidOperationException("The AI request record was not found.");
        var message = new Casemessage
        {
            CaseMessageId = Guid.NewGuid(),
            AuthorId = AiSystemAccount.AccountId,
            CaseId = caseId,
            MessageText = reply,
            Origin = "ai",
            CreatedAt = DateTime.UtcNow
        };
        aiRequest.CaseMessageId = message.CaseMessageId;
        aiRequest.CaseMessage = message;
        _caseMessageRepository.PrepareCreate(message);
        _aiRequestRepository.PrepareUpdate(aiRequest);
        await _caseMessageRepository.SaveAsync();

        await _activityLogService.LogAsync(AiSystemAccount.AccountId, "aiReplyPosted",
            $"AdviseCare AI replied on case {caseId}");
        await _notificationService.NotifyAsync(caseRecord.StudentId, "New reply from AdviseCare AI",
            "AdviseCare AI replied to your support case. Ask for a person at any time.",
            $"/cases/{caseId}");
    }

    private async Task ReturnToHumanInternalAsync(Guid caseId, Guid actorId, string reason, string activityType)
    {
        var caseRecord = await GetCaseAsync(caseId);
        if (caseRecord.AdvisorId != AiSystemAccount.AccountId)
            throw new ConflictException("This case is not currently assigned to AdviseCare AI.");

        var now = DateTime.UtcNow;
        var fromStage = caseRecord.CurrentStage;
        caseRecord.AdvisorId = null;
        caseRecord.Advisor = null;
        caseRecord.CurrentStage = "pending";
        caseRecord.AiReturnedAt = now;
        _caseRepository.PrepareUpdate(caseRecord);
        AddStageHistory(caseRecord, actorId, fromStage, "pending", reason, now);
        await _caseRepository.SaveAsync();

        if (activityType != "caseReturnedToHuman")
            await _activityLogService.LogAsync(actorId, activityType, $"Returned case {caseId} to the human queue: {reason}");
        await _activityLogService.LogAsync(actorId, "caseReturnedToHuman", $"Returned case {caseId} to the human queue: {reason}");
        await _notificationService.NotifyAsync(caseRecord.StudentId, "A person will follow up",
            "Your case has been returned to the human advisor queue. A Programme Head will arrange help.",
            $"/cases/{caseId}");
        await NotifyProgrammeHeadsAsync(caseId, "Case returned to human queue", $"Case {caseId} was returned: {reason}");
    }

    private async Task BlockAndReturnAsync(Guid caseId, string reason)
    {
        await _activityLogService.LogAsync(AiSystemAccount.AccountId, "aiReplyBlocked",
            $"AdviseCare AI stopped replying on case {caseId}: {reason}");
        await ReturnToHumanInternalAsync(caseId, AiSystemAccount.AccountId, reason, "caseReturnedToHuman");
    }

    private async Task NotifyProgrammeHeadsAsync(Guid caseId, string title, string message)
    {
        var programmeHeads = await _accountRoleRepository.SearchAsyncInclude(
            accountRole => accountRole.Role.RoleName == ProgrammeHeadRole &&
                           accountRole.Account.Status == "active" &&
                           !accountRole.Account.IsSystem,
            accountRole => accountRole.Account,
            accountRole => accountRole.Role);
        foreach (var programmeHead in programmeHeads.Select(accountRole => accountRole.Account).DistinctBy(account => account.AccountId))
            await _notificationService.NotifyAsync(programmeHead.AccountId, title, message, $"/head/ai-cases?caseId={caseId}");
    }

    private async Task<Case> GetCaseAsync(Guid caseId)
    {
        return await _caseRepository.GetByIdAsyncInclude(
                   caseId,
                   caseRecord => caseRecord.Student.Studentprofile,
                   caseRecord => caseRecord.Student,
                   caseRecord => caseRecord.Advisor,
                   caseRecord => caseRecord.SupportCategory,
                   caseRecord => caseRecord.Subject)
               ?? throw new NotFoundException("Case not found.");
    }

    private void AddStageHistory(Case caseRecord, Guid changedBy, string fromStage, string toStage, string reason, DateTime changedAt)
    {
        _caseStageHistoryRepository.PrepareCreate(new Casestagehistory
        {
            CaseStageHistoryId = Guid.NewGuid(),
            CaseId = caseRecord.CaseId,
            ChangedBy = changedBy,
            FromStage = fromStage,
            ToStage = toStage,
            Reason = reason,
            ChangedAt = changedAt
        });
    }

    private static bool ContainsCrisisContent(string? text)
    {
        return !string.IsNullOrWhiteSpace(text) &&
               CrisisTerms.Any(term => text.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    private static AiSuitabilityRuleResponse Rule(string name, bool passed, string reason)
    {
        return new AiSuitabilityRuleResponse { Name = name, Passed = passed, Reason = passed ? string.Empty : reason };
    }
}
