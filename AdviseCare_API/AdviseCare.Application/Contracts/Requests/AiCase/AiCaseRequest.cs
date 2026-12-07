using System.ComponentModel.DataAnnotations;

namespace AdviseCare.Application.Contracts.Requests.AiCase
{
    public class AssignAiCaseRequest
    {
        [StringLength(500, ErrorMessage = "Note cannot exceed 500 characters.")]
        public string Note { get; set; } = string.Empty;
    }

    public class ReturnAiCaseRequest
    {
        [Required(ErrorMessage = "Reason is required."), StringLength(500,
            ErrorMessage = "Reason cannot exceed 500 characters.")]
        public string Reason { get; set; } = string.Empty;
    }

    public class CloseAiCaseRequest
    {
        [Required(ErrorMessage = "Reason is required."), StringLength(500,
            ErrorMessage = "Reason cannot exceed 500 characters.")]
        public string Reason { get; set; } = string.Empty;
    }
}
