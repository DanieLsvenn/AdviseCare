namespace AdviseCare.Application.DTOs
{
    // One call to the AI provider
    public class AiProviderRequest
    {
        // replySuggestion, threadSummary or aiReply (the fake provider answers by purpose)
        public string Purpose { get; set; } = string.Empty;
        public string SystemInstruction { get; set; } = string.Empty;
        public string UserPrompt { get; set; } = string.Empty;
        public int MaxOutputTokens { get; set; } = 500;
    }

    // The provider's answer and the token counts it reported
    public class AiProviderResponse
    {
        public string Model { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public int InputTokenCount { get; set; } = 0;
        public int OutputTokenCount { get; set; } = 0;
    }

    // The answer together with the AIREQUESTS row written for the call
    public class AiCallResult
    {
        public Guid AiRequestId { get; set; } = Guid.Empty;
        public string Text { get; set; } = string.Empty;
    }

    // What the AI is given about a case: no names, emails, codes, attachments or data attribute values
    public class AiThreadInput
    {
        public string CategoryName { get; set; } = string.Empty;
        public string SubjectCode { get; set; } = string.Empty;
        public List<AiThreadMessage> Messages { get; set; } = new();
    }

    // One message of the thread, with its author reduced to Student, Advisor or AI
    public class AiThreadMessage
    {
        public string Author { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
    }

    // The non-login AdviseCare AI account (ACCOUNTS.isSystem = 1, seeded by the database script)
    public static class AiSystemAccount
    {
        public static readonly Guid AccountId = Guid.Parse("00000000-0000-0000-0000-0000000000A1");
        public const string FullName = "AdviseCare AI";
    }
}
