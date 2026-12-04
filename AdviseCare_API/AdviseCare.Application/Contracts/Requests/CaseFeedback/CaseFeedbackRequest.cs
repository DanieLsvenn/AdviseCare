using System.ComponentModel.DataAnnotations;

namespace AdviseCare.Application.Contracts.Requests.CaseFeedback
{
    public class SearchCaseFeedbackRequest
    {
        public Guid? AdvisorId { get; set; }
        public Guid? CaseId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        [Range(1, 5, ErrorMessage = "Rating must be between 1 and 5.")]
        public int? Rating { get; set; }
    }

    public class CreateCaseFeedbackRequest
    {
        [Required(ErrorMessage = "Case is required.")]
        public Guid CaseId { get; set; } = Guid.Empty;
        [MaxLength(1000, ErrorMessage = "Comment must be at most 1000 characters.")]
        public string Comment { get; set; } = string.Empty;
        [Required(ErrorMessage = "Rating is required."), Range(1, 5, ErrorMessage = "Rating must be between 1 and 5.")]
        public int Rating { get; set; } = int.MinValue;
    }
}
