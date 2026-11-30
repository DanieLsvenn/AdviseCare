namespace AdviseCare.Application.Contracts.Responses.AiCase
{
    // An open case handled by AdviseCare AI
    public class GetAllAiCaseResponse
    {
        public Guid CaseId { get; set; } = Guid.Empty;
        public Guid StudentId { get; set; } = Guid.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string RequestReason { get; set; } = string.Empty;
        public string StudentFullName { get; set; } = string.Empty;
        public DateTime OpenedAt { get; set; }
        public string CurrentStage { get; set; } = string.Empty;
    }

    public class GetAiCaseSuitabilityResponse
    {
        public Guid CaseId { get; set; } = Guid.Empty;
        public List<AiCaseSuitabilityRuleResponse> Rules { get; set; } = new();
        public bool IsSuitable { get; set; } = false;
    }

    // One suitability rule; Reason is empty when the rule passed
    public class AiCaseSuitabilityRuleResponse
    {
        public string Name { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public bool Passed { get; set; } = false;
    }

    public class AssignAiCaseResponse
    {
        public Guid CaseId { get; set; } = Guid.Empty;
        public Guid AdvisorId { get; set; } = Guid.Empty;
        public string AdvisorFullName { get; set; } = string.Empty;
        public string CurrentStage { get; set; } = string.Empty;
    }

    public class ReturnAiCaseResponse
    {
        public Guid CaseId { get; set; } = Guid.Empty;
        public string Reason { get; set; } = string.Empty;
        public DateTime? AiReturnedAt { get; set; }
        public string CurrentStage { get; set; } = string.Empty;
    }
}
