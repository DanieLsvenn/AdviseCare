namespace AdviseCare.Application.Contracts.Responses.Ai;

public sealed class AiSuitabilityResponse
{
    public bool IsSuitable { get; set; }
    public List<AiSuitabilityRuleResponse> Rules { get; set; } = new();
}

public sealed class AiSuitabilityRuleResponse
{
    public string Name { get; set; } = string.Empty;
    public bool Passed { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public sealed class AiHandledCaseResponse
{
    public Guid CaseId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string RequestReason { get; set; } = string.Empty;
    public DateTime OpenedAt { get; set; }
}
