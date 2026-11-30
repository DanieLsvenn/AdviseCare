namespace AdviseCare.Infrastructure.Configuration
{
    // "Ai" section of appsettings.json (on MonsterASP: Ai__ApiKey, Ai__Model, ...); the key is never committed
    public class AiSettings
    {
        public string ApiKey { get; set; } = string.Empty;
        public string Model { get; set; } = "gemini-3.5-flash-lite";
        public int DailyTokenBudget { get; set; } = 200_000;
        public int MaxAiRepliesPerCasePerDay { get; set; } = 10;
        public int MaxOutputTokens { get; set; } = 500;
        public int MaxRequestsPerUserPerDay { get; set; } = 100;
        public int TimeoutSeconds { get; set; } = 25;
        public bool Enabled { get; set; } = true;
        // true = fake AI mode: fixed, labelled demo answers with no key, internet or cost (tests and demos);
        // false = the real Gemini AI, which needs the key and internet (without them every AI call answers 503)
        public bool UseFakeAi { get; set; } = false;
    }
}
