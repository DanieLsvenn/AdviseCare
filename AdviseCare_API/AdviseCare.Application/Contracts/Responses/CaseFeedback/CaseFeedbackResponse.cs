namespace AdviseCare.Application.Contracts.Responses.CaseFeedback
{
    public class GetAllCaseFeedbackResponse
    {
        public Guid CaseFeedbackId { get; set; } = Guid.Empty;
        public Guid AdvisorId { get; set; } = Guid.Empty;
        public Guid CaseId { get; set; } = Guid.Empty;
        public Guid CreatedBy { get; set; } = Guid.Empty;
        public string AdvisorFullName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string Comment { get; set; } = string.Empty;
        public string StudentCode { get; set; } = string.Empty;
        public string StudentEmail { get; set; } = string.Empty;
        public string StudentFullName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public int Rating { get; set; } = 0;
    }

    public class GetAllCaseFeedbackWithPaginationResponse
    {
        public Guid CaseFeedbackId { get; set; } = Guid.Empty;
        public Guid AdvisorId { get; set; } = Guid.Empty;
        public Guid CaseId { get; set; } = Guid.Empty;
        public Guid CreatedBy { get; set; } = Guid.Empty;
        public string AdvisorFullName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string Comment { get; set; } = string.Empty;
        public string StudentCode { get; set; } = string.Empty;
        public string StudentEmail { get; set; } = string.Empty;
        public string StudentFullName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public int Rating { get; set; } = 0;
    }

    public class GetCaseFeedbackByIdResponse
    {
        public Guid CaseFeedbackId { get; set; } = Guid.Empty;
        public Guid AdvisorId { get; set; } = Guid.Empty;
        public Guid CaseId { get; set; } = Guid.Empty;
        public Guid CreatedBy { get; set; } = Guid.Empty;
        public string AdvisorFullName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string Comment { get; set; } = string.Empty;
        public string StudentCode { get; set; } = string.Empty;
        public string StudentEmail { get; set; } = string.Empty;
        public string StudentFullName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public int Rating { get; set; } = 0;
    }

    public class SearchCaseFeedbackResponse
    {
        public Guid CaseFeedbackId { get; set; } = Guid.Empty;
        public Guid AdvisorId { get; set; } = Guid.Empty;
        public Guid CaseId { get; set; } = Guid.Empty;
        public Guid CreatedBy { get; set; } = Guid.Empty;
        public string AdvisorFullName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string Comment { get; set; } = string.Empty;
        public string StudentCode { get; set; } = string.Empty;
        public string StudentEmail { get; set; } = string.Empty;
        public string StudentFullName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public int Rating { get; set; } = 0;
    }

    public class CreateCaseFeedbackResponse
    {
        public Guid CaseFeedbackId { get; set; } = Guid.Empty;
        public Guid AdvisorId { get; set; } = Guid.Empty;
        public Guid CaseId { get; set; } = Guid.Empty;
        public string AdvisorFullName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string Comment { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public int Rating { get; set; } = 0;
    }

    public class GetMyCaseFeedbackResponse
    {
        public Guid CaseFeedbackId { get; set; } = Guid.Empty;
        public Guid AdvisorId { get; set; } = Guid.Empty;
        public Guid CaseId { get; set; } = Guid.Empty;
        public string AdvisorFullName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string Comment { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public int Rating { get; set; } = 0;
    }

    public class GetAdvisorFeedbackSummaryResponse
    {
        public Guid AdvisorId { get; set; } = Guid.Empty;
        public List<AdvisorFeedbackCommentResponse> Feedbacks { get; set; } = new();
        public double? AverageRating { get; set; }
        public int RatingCount { get; set; } = 0;
    }

    public class AdvisorFeedbackCommentResponse
    {
        public Guid CaseFeedbackId { get; set; } = Guid.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string Comment { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public int Rating { get; set; } = 0;
    }
}
