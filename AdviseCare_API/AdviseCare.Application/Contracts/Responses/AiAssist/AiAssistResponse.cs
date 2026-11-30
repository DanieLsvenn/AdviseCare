namespace AdviseCare.Application.Contracts.Responses.AiAssist
{
    // A draft for the advisor to edit; nothing is posted. Send it back as aiRequestId with POST /api/CaseMessages to mark the message aiAssisted
    public class SuggestReplyAiAssistResponse
    {
        public Guid AiRequestId { get; set; } = Guid.Empty;
        public string DraftText { get; set; } = string.Empty;
    }

    // A summary for the advisor only; nothing is saved
    public class SummarizeAiAssistResponse
    {
        public Guid AiRequestId { get; set; } = Guid.Empty;
        public string SummaryText { get; set; } = string.Empty;
    }
}
