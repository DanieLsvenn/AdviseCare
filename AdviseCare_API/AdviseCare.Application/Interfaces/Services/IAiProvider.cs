using AdviseCare.Application.DTOs;

namespace AdviseCare.Application.Interfaces.Services
{
    // One AI provider (Gemini, or Fake for tests and the demo): sends one prompt and returns the text and token counts
    public interface IAiProvider
    {
        Task<AiProviderResponse> GenerateAsync(AiProviderRequest request);
    }
}
