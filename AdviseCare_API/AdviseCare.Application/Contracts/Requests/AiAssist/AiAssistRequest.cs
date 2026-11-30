using System.ComponentModel.DataAnnotations;

namespace AdviseCare.Application.Contracts.Requests.AiAssist
{
    public class SuggestReplyAiAssistRequest
    {
        [Required(ErrorMessage = "Case is required.")]
        public Guid CaseId { get; set; } = Guid.Empty;
        // Optional wish for the draft, e.g. "make it shorter" or "ask about attendance"
        [StringLength(300, ErrorMessage = "Instruction cannot exceed 300 characters.")]
        public string Instruction { get; set; } = string.Empty;
    }

    public class SummarizeAiAssistRequest
    {
        [Required(ErrorMessage = "Case is required.")]
        public Guid CaseId { get; set; } = Guid.Empty;
    }
}
