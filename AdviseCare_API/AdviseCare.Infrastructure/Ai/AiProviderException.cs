namespace AdviseCare.Infrastructure.Ai
{
    // The AI provider failed or answered with nothing usable; AiService turns it into a 503 for the caller
    public class AiProviderException : Exception
    {
        public AiProviderException(string message) : base(message) { }
    }
}
