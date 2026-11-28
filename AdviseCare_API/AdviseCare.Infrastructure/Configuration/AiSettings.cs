namespace AdviseCare.Infrastructure.Configuration;

public sealed class AiSettings
{
    public bool Enabled { get; set; } = true;
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gemini-3.5-flash-lite";
    public int TimeoutSeconds { get; set; } = 25;
    public int MaxOutputTokens { get; set; } = 500;
    public int DailyTokenBudget { get; set; } = 200_000;
    public int MaxRequestsPerUserPerDay { get; set; } = 100;
    public int MaxAiRepliesPerCasePerDay { get; set; } = 10;
}
