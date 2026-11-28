using System.ComponentModel.DataAnnotations;

namespace AdviseCare.Application.Contracts.Requests.Ai;

public sealed class SuggestReplyRequest
{
    [Required]
    public Guid CaseId { get; set; }

    [StringLength(300, ErrorMessage = "Instruction cannot exceed 300 characters.")]
    public string? Instruction { get; set; }
}

public sealed class SummarizeThreadRequest
{
    [Required]
    public Guid CaseId { get; set; }
}
