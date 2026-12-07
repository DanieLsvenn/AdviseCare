using AdviseCare.Application.DTOs;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Http.Json;
using System.Text.Json;

namespace AdviseCare.Infrastructure.Ai
{
    // Google Gemini REST APIs: use Interactions for search or attachments, generateContent for simple prompts.
    public class GeminiAiProvider : IAiProvider
    {
        private readonly HttpClient _httpClient;
        private readonly AiSettings _settings;
        private readonly ILogger<GeminiAiProvider>? _logger;

        public GeminiAiProvider(
            HttpClient httpClient,
            IOptions<AiSettings> settings,
            ILogger<GeminiAiProvider>? logger = null)
        {
            _httpClient = httpClient;
            _settings = settings.Value;
            _logger = logger;
            _httpClient.BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/");
            _httpClient.Timeout = TimeSpan.FromSeconds(Math.Clamp(_settings.TimeoutSeconds, 5, 120));
        }

        // Generate one answer
        public async Task<AiProviderResponse> GenerateAsync(AiProviderRequest request)
        {
            if (string.IsNullOrWhiteSpace(_settings.ApiKey))
                throw new AiProviderException("The AI provider API key is not configured.");

            if (request.Attachments.Count > 0)
                return await GenerateInteractionAsync(request);

            if (request.UseGoogleSearch)
            {
                try
                {
                    return await GenerateInteractionAsync(request);
                }
                catch (AiProviderException exception)
                {
                    _logger?.LogWarning(exception, "Gemini Interactions failed; retrying without Google Search.");
                }
                catch (HttpRequestException exception)
                {
                    _logger?.LogWarning(exception, "Gemini Interactions request failed; retrying without Google Search.");
                }
                catch (TaskCanceledException exception)
                {
                    _logger?.LogWarning(exception, "Gemini Interactions request timed out; retrying without Google Search.");
                }

                return await GenerateContentAsync(request, googleSearchUnavailable: true);
            }

            return await GenerateContentAsync(request);
        }

        private async Task<AiProviderResponse> GenerateContentAsync(
            AiProviderRequest request,
            bool googleSearchUnavailable = false)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, $"models/{Uri.EscapeDataString(_settings.Model)}:generateContent");
            message.Headers.TryAddWithoutValidation("x-goog-api-key", _settings.ApiKey);
            message.Content = JsonContent.Create(new
            {
                system_instruction = new
                {
                    parts = new[]
                    {
                        new
                        {
                            text = googleSearchUnavailable
                                ? $"{request.SystemInstruction} Google Search is unavailable for this reply. Do not claim to have searched or invent external links; answer from the supplied context and explain if current information cannot be verified."
                                : request.SystemInstruction
                        }
                    }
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

        private async Task<AiProviderResponse> GenerateInteractionAsync(AiProviderRequest request)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, "interactions");
            message.Headers.TryAddWithoutValidation("x-goog-api-key", _settings.ApiKey);
            var input = new List<object> { new { type = "text", text = request.UserPrompt } };
            foreach (var attachment in request.Attachments)
            {
                var type = attachment.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                    ? "image"
                    : "document";
                input.Add(new
                {
                    type,
                    data = Convert.ToBase64String(attachment.Content),
                    mime_type = attachment.ContentType
                });
            }

            var payload = new Dictionary<string, object?>
            {
                ["model"] = _settings.Model,
                ["input"] = input,
                ["system_instruction"] = request.SystemInstruction,
                ["generation_config"] = new
                {
                    max_output_tokens = request.MaxOutputTokens
                },
                ["store"] = false
            };
            if (request.UseGoogleSearch)
                payload["tools"] = new[] { new { type = "google_search" } };
            message.Content = JsonContent.Create(payload);

            using var response = await _httpClient.SendAsync(message);
            if (!response.IsSuccessStatusCode)
                throw new AiProviderException($"Gemini returned HTTP {(int)response.StatusCode}.");

            try
            {
                using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
                var root = document.RootElement;
                var text = ReadInteractionText(root);
                if (string.IsNullOrWhiteSpace(text))
                    throw new AiProviderException("Gemini returned no text.");

                text = AddGroundedSources(text, ReadInteractionSources(root));
                var usage = root.TryGetProperty("usage", out var usageMetadata) ? usageMetadata : default;
                return new AiProviderResponse
                {
                    Model = _settings.Model,
                    Text = text.Trim(),
                    InputTokenCount = ReadTokenCount(usage, "input_tokens"),
                    OutputTokenCount = ReadTokenCount(usage, "output_tokens")
                };
            }
            catch (JsonException)
            {
                throw new AiProviderException("Gemini returned an invalid response.");
            }
        }

        private static List<(string Title, string Uri)> ReadInteractionSources(JsonElement Root)
        {
            var sources = new List<(string Title, string Uri)>();
            if (!Root.TryGetProperty("steps", out var steps) || steps.ValueKind != JsonValueKind.Array)
                return sources;

            foreach (var step in steps.EnumerateArray())
            {
                if (!step.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var block in content.EnumerateArray())
                {
                    if (!block.TryGetProperty("annotations", out var annotations) || annotations.ValueKind != JsonValueKind.Array)
                        continue;

                    foreach (var annotation in annotations.EnumerateArray())
                    {
                        if (!annotation.TryGetProperty("type", out var type) ||
                            type.GetString() != "url_citation" ||
                            !annotation.TryGetProperty("url", out var urlElement) ||
                            urlElement.GetString() is not string uri ||
                            !Uri.TryCreate(uri, UriKind.Absolute, out var parsed) ||
                            parsed.Scheme != Uri.UriSchemeHttps)
                            continue;

                        var title = annotation.TryGetProperty("title", out var titleElement)
                            ? titleElement.GetString()?.Replace('\r', ' ').Replace('\n', ' ').Trim() ?? parsed.Host
                            : parsed.Host;
                        sources.Add((title.Length > 70 ? title[..70] : title, uri));
                    }
                }
            }

            return sources
                .DistinctBy(source => source.Uri, StringComparer.OrdinalIgnoreCase)
                .Take(2)
                .ToList();
        }

        private static string ReadInteractionText(JsonElement Root)
        {
            if (!Root.TryGetProperty("steps", out var steps) || steps.ValueKind != JsonValueKind.Array)
                return string.Empty;

            return string.Join(
                Environment.NewLine,
                steps.EnumerateArray()
                    .Where(step => step.TryGetProperty("type", out var type) && type.GetString() == "model_output")
                    .Where(step => step.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
                    .SelectMany(step => step.GetProperty("content").EnumerateArray())
                    .Where(block => block.TryGetProperty("type", out var type) && type.GetString() == "text")
                    .Where(block => block.TryGetProperty("text", out _))
                    .Select(block => block.GetProperty("text").GetString())
                    .Where(text => !string.IsNullOrWhiteSpace(text)));
        }

        private static string AddGroundedSources(string Text, List<(string Title, string Uri)> Sources)
        {
            var sourceLines = Sources
                .Where(source => source.Uri.Length <= 180)
                .Select(source => $"{source.Title}: {source.Uri}")
                .ToList();
            if (sourceLines.Count == 0)
                return Text;

            var sourceSection = $"Sources:{Environment.NewLine}{string.Join(Environment.NewLine, sourceLines)}";
            var answerLimit = 1000 - sourceSection.Length - Environment.NewLine.Length * 2;
            var answer = Text.Trim();
            if (answer.Length > answerLimit)
                answer = answer[..Math.Max(0, answerLimit - 3)].TrimEnd() + "...";

            return $"{answer}{Environment.NewLine}{Environment.NewLine}{sourceSection}";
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
