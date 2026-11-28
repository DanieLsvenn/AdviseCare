namespace AdviseCare.Application.Contracts.Responses.Ai;

public sealed class AiDraftResponse
{
    public Guid AiRequestId { get; set; }
    public string DraftText { get; set; } = string.Empty;
}

public sealed class AiSummaryResponse
{
    public Guid AiRequestId { get; set; }
    public string SummaryText { get; set; } = string.Empty;
}
