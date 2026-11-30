using AdviseCare.Application.DTOs;
using AdviseCare.Application.Interfaces.Services;

namespace AdviseCare.Infrastructure.Ai
{
    // Fixed, clearly labelled demo answers (Ai:UseFakeAi = true): no key, no internet and no cost, for tests and a demo without
    // the Gemini key. Every rule, limit, log and label works exactly as with the real provider; only the text is canned
    public class FakeAiProvider : IAiProvider
    {
        private const string ModelName = "fake";

        // Generate one answer for the purpose of the call
        public Task<AiProviderResponse> GenerateAsync(AiProviderRequest request)
        {
            var text = request.Purpose switch
            {
                "replySuggestion" =>
                    "[Demo AI draft] Thank you for your message. Let's look at this together: could you tell me which subjects you are " +
                    "finding hardest this term and how your recent marks look? Then we can agree on the next steps.",
                "threadSummary" =>
                    "[Demo AI summary] The student asked for academic help. The advisor has replied and asked for more detail. " +
                    "Still open: the student's answer and the next steps to agree on.",
                _ =>
                    "[Demo AI reply] Thank you for your question. For a study plan, start with the subjects you still need to pass, " +
                    "keep a balanced load, and check the curriculum for prerequisites. A human advisor can follow up whenever you ask for a person."
            };

            return Task.FromResult(new AiProviderResponse
            {
                Model = ModelName,
                Text = text,
                InputTokenCount = 0,
                OutputTokenCount = 0
            });
        }
    }
}
