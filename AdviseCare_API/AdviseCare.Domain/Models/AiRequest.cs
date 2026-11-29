namespace AdviseCare.Domain.Models;

public partial class AiRequest
{
    public Guid AiRequestId { get; set; }

    public Guid CaseId { get; set; }

    public Guid? CaseMessageId { get; set; }

    public Guid RequestedBy { get; set; }

    public string? ErrorMessage { get; set; }

    public string Model { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public int InputTokenCount { get; set; }

    public int OutputTokenCount { get; set; }

    public string Purpose { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public virtual Casemessage? CaseMessage { get; set; }
}
