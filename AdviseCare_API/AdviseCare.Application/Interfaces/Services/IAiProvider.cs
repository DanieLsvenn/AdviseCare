using AdviseCare.Application.DTOs;

namespace AdviseCare.Application.Interfaces.Services;

public interface IAiProvider
{
    Task<AiProviderResponse> GenerateAsync(AiProviderRequest request, CancellationToken cancellationToken = default);
}
