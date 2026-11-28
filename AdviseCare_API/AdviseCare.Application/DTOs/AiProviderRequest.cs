namespace AdviseCare.Application.DTOs;

public sealed record AiProviderRequest(string SystemInstruction, string UserPrompt, int MaxOutputTokens);

public sealed record AiProviderResponse(string Text, string Model, int InputTokenCount, int OutputTokenCount);

public sealed record AiCallResult(Guid AiRequestId, AiProviderResponse Response);

public sealed class AiProviderException : Exception
{
    public AiProviderException(string message) : base(message) { }
}

public sealed record AiThreadMessage(string Author, string Text);
