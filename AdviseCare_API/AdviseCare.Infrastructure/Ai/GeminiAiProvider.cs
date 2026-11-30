using AdviseCare.Application.DTOs;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Infrastructure.Configuration;
using Microsoft.Extensions.Options;
using System.Net.Http.Json;
using System.Text.Json;

namespace AdviseCare.Infrastructure.Ai
{
    // Google Gemini (generateContent REST API): one system instruction and one user prompt per call, temperature 0.3
    public class GeminiAiProvider : IAiProvider
    {
        private readonly HttpClient _httpClient;
        private readonly AiSettings _settings;

        public GeminiAiProvider(HttpClient httpClient, IOptions<AiSettings> settings)
        {
            _httpClient = httpClient;
            _settings = settings.Value;
            _httpClient.BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/");
            _httpClient.Timeout = TimeSpan.FromSeconds(Math.Clamp(_settings.TimeoutSeconds, 5, 120));
        }

        // Generate one answer
        public async Task<AiProviderResponse> GenerateAsync(AiProviderRequest request)
        {
            if (string.IsNullOrWhiteSpace(_settings.ApiKey))
                throw new AiProviderException("The AI provider API key is not configured.");

            using var message = new HttpRequestMessage(HttpMethod.Post, $"models/{Uri.EscapeDataString(_settings.Model)}:generateContent");
            message.Headers.TryAddWithoutValidation("x-goog-api-key", _settings.ApiKey);
            message.Content = JsonContent.Create(new
            {
                system_instruction = new
                {
                    parts = new[] { new { text = request.SystemInstruction } }
                },
                contents = new[]
                {
                    new
                    {
                        role = "user",
                        parts = new[] { new { text = request.UserPrompt } }
                    }
                },
                generationConfig = new
                {
                    maxOutputTokens = request.MaxOutputTokens,
                    temperature = 0.3
                }
            });

            using var response = await _httpClient.SendAsync(message);
            if (!response.IsSuccessStatusCode)
                throw new AiProviderException($"Gemini returned HTTP {(int)response.StatusCode}.");

            try
            {
                using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
                var root = document.RootElement;
                var text = ReadResponseText(root);
                if (string.IsNullOrWhiteSpace(text))
                    throw new AiProviderException("Gemini returned no text.");

                var usage = root.TryGetProperty("usageMetadata", out var usageMetadata) ? usageMetadata : default;
                return new AiProviderResponse
                {
                    Model = _settings.Model,
                    Text = text.Trim(),
                    InputTokenCount = ReadTokenCount(usage, "promptTokenCount"),
                    OutputTokenCount = ReadTokenCount(usage, "candidatesTokenCount")
                };
            }
            catch (JsonException)
            {
                throw new AiProviderException("Gemini returned an invalid response.");
            }
        }

        // Helper: the text parts of the first candidate
        private static string ReadResponseText(JsonElement Root)
        {
            if (!Root.TryGetProperty("candidates", out var candidates) ||
                candidates.ValueKind != JsonValueKind.Array ||
                candidates.GetArrayLength() == 0)
                return string.Empty;

            var candidate = candidates[0];
            if (!candidate.TryGetProperty("content", out var content) ||
                !content.TryGetProperty("parts", out var parts) ||
                parts.ValueKind != JsonValueKind.Array)
                return string.Empty;

            return string.Join(
                Environment.NewLine,
                parts.EnumerateArray()
                    .Where(part => part.TryGetProperty("text", out _))
                    .Select(part => part.GetProperty("text").GetString())
                    .Where(part => !string.IsNullOrWhiteSpace(part)));
        }

        // Helper: a token count from usageMetadata (0 when missing)
        private static int ReadTokenCount(JsonElement Usage, string PropertyName)
        {
            return Usage.ValueKind == JsonValueKind.Object &&
                Usage.TryGetProperty(PropertyName, out var value) &&
                value.TryGetInt32(out var count)
                    ? Math.Max(0, count)
                    : 0;
        }
    }
}
