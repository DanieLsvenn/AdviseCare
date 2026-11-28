using System.ComponentModel.DataAnnotations;

namespace AdviseCare.Application.Contracts.Requests.Ai;

public sealed class AssignAiCaseRequest
{
    [MaxLength(500)]
    public string? Note { get; set; }
}

public sealed class ReturnAiCaseRequest
{
    [Required]
    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;
}
