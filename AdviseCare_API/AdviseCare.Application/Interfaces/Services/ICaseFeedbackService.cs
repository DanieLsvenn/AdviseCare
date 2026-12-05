using AdviseCare.Application.Contracts.Requests.CaseFeedback;
using AdviseCare.Application.Contracts.Responses.CaseFeedback;

namespace AdviseCare.Application.Interfaces.Services
{
    public interface ICaseFeedbackService
    {
        Task<IEnumerable<GetAllCaseFeedbackResponse>> GetAll();
        Task<IEnumerable<GetAllCaseFeedbackWithPaginationResponse>> GetAllWithPaginationAsync(int page, int pageSize);
        Task<GetCaseFeedbackByIdResponse> GetByIdAsync(Guid CallerId, Guid CaseFeedbackId);
        Task<List<SearchCaseFeedbackResponse>> SearchAsync(SearchCaseFeedbackRequest request);
        Task<CreateCaseFeedbackResponse> CreateAsync(Guid CreatorId, CreateCaseFeedbackRequest request);
        Task<List<GetMyCaseFeedbackResponse>> GetMyAllAsync(Guid StudentId);
        Task<GetAdvisorFeedbackSummaryResponse> GetAdvisorSummaryAsync(Guid AdvisorId);
    }
}
