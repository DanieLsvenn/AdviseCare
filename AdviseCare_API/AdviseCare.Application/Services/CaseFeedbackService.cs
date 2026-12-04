using AdviseCare.Application.Contracts.Requests.CaseFeedback;
using AdviseCare.Application.Contracts.Responses.CaseFeedback;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Repository;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;
using System.Linq.Expressions;

namespace AdviseCare.Application.Services
{
    // Case feedback (EX19): after a case is closed its student rates it once (1-5 stars, optional comment); the rating stays tied to the advisor
    // who handled the case. Who reads it (QC-239): the Programme Head sees every rating and comment with the names; an advisor sees only their
    // own average and their comments without the student's name; a student sees their own ratings.
    public class CaseFeedbackService : ICaseFeedbackService
    {
        private readonly IGenericRepository<Casefeedback> _caseFeedbackRepository;
        private readonly IGenericRepository<Case> _caseRepository;
        private readonly IGenericRepository<AccountRole> _accountRoleRepository;
        private readonly INotificationService _notificationService;
        private readonly IActivityLogService _activityLogService;

        public CaseFeedbackService(
            IGenericRepository<Casefeedback> caseFeedbackRepository,
            IGenericRepository<Case> caseRepository,
            IGenericRepository<AccountRole> accountRoleRepository,
            INotificationService notificationService,
            IActivityLogService activityLogService)
        {
            _caseFeedbackRepository = caseFeedbackRepository;
            _caseRepository = caseRepository;
            _accountRoleRepository = accountRoleRepository;
            _notificationService = notificationService;
            _activityLogService = activityLogService;
        }

        // Get all Case feedbacks (Programme Head), newest first
        public async Task<IEnumerable<GetAllCaseFeedbackResponse>> GetAll()
        {
            var feedbacks = await GetFeedbacksAsync(f => true);

            return feedbacks.Select(f => new GetAllCaseFeedbackResponse
            {
                CaseFeedbackId = f.CaseFeedbackId,
                AdvisorId = f.AdvisorId,
                CaseId = f.CaseId,
                CreatedBy = f.CreatedBy,
                AdvisorFullName = f.Advisor.FullName,
                CategoryName = f.Case.SupportCategory.CategoryName,
                Comment = f.Comment ?? string.Empty,
                StudentCode = f.CreatedByNavigation.Studentprofile?.StudentCode ?? string.Empty,
                StudentEmail = f.CreatedByNavigation.Email,
                StudentFullName = f.CreatedByNavigation.FullName,
                CreatedAt = f.CreatedAt,
                Rating = f.Rating
            });
        }

        // Get all Case feedbacks with pagination (Programme Head)
        public async Task<IEnumerable<GetAllCaseFeedbackWithPaginationResponse>> GetAllWithPaginationAsync(int page, int pageSize)
        {
            if (page < 1 || pageSize < 1)
                throw new ValidationException("Page and page size must be at least 1.");

            var feedbacks = await GetFeedbacksAsync(f => true);

            return feedbacks
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(f => new GetAllCaseFeedbackWithPaginationResponse
                {
                    CaseFeedbackId = f.CaseFeedbackId,
                    AdvisorId = f.AdvisorId,
                    CaseId = f.CaseId,
                    CreatedBy = f.CreatedBy,
                    AdvisorFullName = f.Advisor.FullName,
                    CategoryName = f.Case.SupportCategory.CategoryName,
                    Comment = f.Comment ?? string.Empty,
                    StudentCode = f.CreatedByNavigation.Studentprofile?.StudentCode ?? string.Empty,
                    StudentEmail = f.CreatedByNavigation.Email,
                    StudentFullName = f.CreatedByNavigation.FullName,
                    CreatedAt = f.CreatedAt,
                    Rating = f.Rating
                });
        }

        // Get Case feedback by Id: the Programme Head reads any, the student their own, the advisor their own without the student's name
        public async Task<GetCaseFeedbackByIdResponse> GetByIdAsync(Guid CallerId, Guid CaseFeedbackId)
        {
            var feedback = (await GetFeedbacksAsync(f => f.CaseFeedbackId == CaseFeedbackId)).FirstOrDefault()
                ?? throw new NotFoundException("Case feedback not found.");

            var roles = await GetRoleNamesAsync(CallerId);
            var isProgrammeHead = roles.Contains("Programme Head");
            var isOwnAdvisor = feedback.AdvisorId == CallerId;
            if (!isProgrammeHead && feedback.CreatedBy != CallerId && !isOwnAdvisor)
                throw new NotFoundException("Case feedback not found.");

            var response = new GetCaseFeedbackByIdResponse
            {
                CaseFeedbackId = feedback.CaseFeedbackId,
                AdvisorId = feedback.AdvisorId,
                CaseId = feedback.CaseId,
                CreatedBy = feedback.CreatedBy,
                AdvisorFullName = feedback.Advisor.FullName,
                CategoryName = feedback.Case.SupportCategory.CategoryName,
                Comment = feedback.Comment ?? string.Empty,
                StudentCode = feedback.CreatedByNavigation.Studentprofile?.StudentCode ?? string.Empty,
                StudentEmail = feedback.CreatedByNavigation.Email,
                StudentFullName = feedback.CreatedByNavigation.FullName,
                CreatedAt = feedback.CreatedAt,
                Rating = feedback.Rating
            };
            if (!isProgrammeHead && isOwnAdvisor)
            {
                // The advisor never learns who gave the rating (QC-239)
                response.CreatedBy = Guid.Empty;
                response.StudentCode = string.Empty;
                response.StudentEmail = string.Empty;
                response.StudentFullName = string.Empty;
            }
            return response;
        }

        // Search Case feedbacks (Programme Head) by advisor, case, rating and the date it was given (both dates inclusive)
        public async Task<List<SearchCaseFeedbackResponse>> SearchAsync(SearchCaseFeedbackRequest request)
        {
            var from = request.FromDate?.Date;
            var toExclusive = request.ToDate?.Date.AddDays(1);
            if (from != null && toExclusive != null && toExclusive <= from)
                throw new ValidationException("The to date must not be before the from date.");

            var feedbacks = await GetFeedbacksAsync(f =>
                (request.AdvisorId == null || f.AdvisorId == request.AdvisorId) &&
                (request.CaseId == null || f.CaseId == request.CaseId) &&
                (request.Rating == null || f.Rating == request.Rating) &&
                (from == null || f.CreatedAt >= from) &&
                (toExclusive == null || f.CreatedAt < toExclusive));

            return feedbacks.Select(f => new SearchCaseFeedbackResponse
            {
                CaseFeedbackId = f.CaseFeedbackId,
                AdvisorId = f.AdvisorId,
                CaseId = f.CaseId,
                CreatedBy = f.CreatedBy,
                AdvisorFullName = f.Advisor.FullName,
                CategoryName = f.Case.SupportCategory.CategoryName,
                Comment = f.Comment ?? string.Empty,
                StudentCode = f.CreatedByNavigation.Studentprofile?.StudentCode ?? string.Empty,
                StudentEmail = f.CreatedByNavigation.Email,
                StudentFullName = f.CreatedByNavigation.FullName,
                CreatedAt = f.CreatedAt,
                Rating = f.Rating
            }).ToList();
        }

        // Create Case feedback: the student of a closed case rates it once; the rating is tied to the case's advisor, who is notified
        public async Task<CreateCaseFeedbackResponse> CreateAsync(Guid CreatorId, CreateCaseFeedbackRequest request)
        {
            var caseRecord = (await _caseRepository.SearchAsyncInclude(c => c.CaseId == request.CaseId,
                    c => c.Advisor, c => c.SupportCategory)).FirstOrDefault();
            if (caseRecord == null || caseRecord.StudentId != CreatorId)
                throw new NotFoundException("Case not found.");
            if (caseRecord.Status != "closed")
                throw new ConflictException("A case can be rated once it is closed.");
            if (caseRecord.AdvisorId == null || caseRecord.Advisor == null)
                throw new ConflictException("This case has no advisor to rate.");
            if (caseRecord.Advisor.IsSystem)
                throw new ConflictException("A case answered by AdviseCare AI cannot be rated.");
            if (await _caseFeedbackRepository.ExistsAsync(f => f.CaseId == request.CaseId))
                throw new ConflictException("You have already rated this case.");

            var comment = (request.Comment ?? string.Empty).Trim();
            var feedback = new Casefeedback
            {
                CaseFeedbackId = Guid.NewGuid(),
                AdvisorId = caseRecord.AdvisorId.Value,
                CaseId = caseRecord.CaseId,
                CreatedBy = CreatorId,
                Comment = comment.Length == 0 ? null : comment,
                CreatedAt = DateTime.UtcNow,
                Rating = request.Rating
            };
            await _caseFeedbackRepository.CreateAsync(feedback);

            await _activityLogService.LogAsync(CreatorId, "caseFeedbackGiven",
                $"Rated the {caseRecord.SupportCategory.CategoryName} case {feedback.Rating}/5");
            await _notificationService.NotifyAsync(feedback.AdvisorId, "New feedback on a closed case",
                $"A student rated a {caseRecord.SupportCategory.CategoryName} case {feedback.Rating}/5. Your feedback summary is on My cases.",
                "/advisor/caseload");

            return new CreateCaseFeedbackResponse
            {
                CaseFeedbackId = feedback.CaseFeedbackId,
                AdvisorId = feedback.AdvisorId,
                CaseId = feedback.CaseId,
                AdvisorFullName = caseRecord.Advisor.FullName,
                CategoryName = caseRecord.SupportCategory.CategoryName,
                Comment = feedback.Comment ?? string.Empty,
                CreatedAt = feedback.CreatedAt,
                Rating = feedback.Rating
            };
        }

        // Get my Case feedbacks (Student): the ratings the student gave, newest first
        public async Task<List<GetMyCaseFeedbackResponse>> GetMyAllAsync(Guid StudentId)
        {
            var feedbacks = await GetFeedbacksAsync(f => f.CreatedBy == StudentId);

            return feedbacks.Select(f => new GetMyCaseFeedbackResponse
            {
                CaseFeedbackId = f.CaseFeedbackId,
                AdvisorId = f.AdvisorId,
                CaseId = f.CaseId,
                AdvisorFullName = f.Advisor.FullName,
                CategoryName = f.Case.SupportCategory.CategoryName,
                Comment = f.Comment ?? string.Empty,
                CreatedAt = f.CreatedAt,
                Rating = f.Rating
            }).ToList();
        }

        // Get the Advisor's feedback summary: their average rating and every rating with its comment, without the student's name (QC-239)
        public async Task<GetAdvisorFeedbackSummaryResponse> GetAdvisorSummaryAsync(Guid AdvisorId)
        {
            var feedbacks = await GetFeedbacksAsync(f => f.AdvisorId == AdvisorId);

            return new GetAdvisorFeedbackSummaryResponse
            {
                AdvisorId = AdvisorId,
                Feedbacks = feedbacks.Select(f => new AdvisorFeedbackCommentResponse
                {
                    CaseFeedbackId = f.CaseFeedbackId,
                    CategoryName = f.Case.SupportCategory.CategoryName,
                    Comment = f.Comment ?? string.Empty,
                    CreatedAt = f.CreatedAt,
                    Rating = f.Rating
                }).ToList(),
                AverageRating = feedbacks.Count == 0 ? null : Math.Round(feedbacks.Average(f => f.Rating), 2),
                RatingCount = feedbacks.Count
            };
        }

        // Helper: load Case feedbacks with the advisor, the student (and profile) and the case category, newest first
        private async Task<List<Casefeedback>> GetFeedbacksAsync(Expression<Func<Casefeedback, bool>> Predicate)
        {
            return await _caseFeedbackRepository.SearchAsyncIncludeOrderBy(Predicate, f => f.CreatedAt, false,
                f => f.Advisor, f => f.CreatedByNavigation.Studentprofile, f => f.Case.SupportCategory);
        }

        // Helper: the role names of an account
        private async Task<HashSet<string>> GetRoleNamesAsync(Guid AccountId)
        {
            return (await _accountRoleRepository.SearchAsyncInclude(ar => ar.AccountId == AccountId, ar => ar.Role))
                .Select(ar => ar.Role.RoleName)
                .ToHashSet();
        }
    }
}
