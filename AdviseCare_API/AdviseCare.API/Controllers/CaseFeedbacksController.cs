using AdviseCare.Application.Contracts.Requests.CaseFeedback;
using AdviseCare.Application.Contracts.Responses;
using AdviseCare.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using System.Security.Claims;

namespace AdviseCare.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class CaseFeedbacksController(ICaseFeedbackService caseFeedbackService) : ControllerBase
    {
        private readonly ICaseFeedbackService _caseFeedbackService = caseFeedbackService;

        // Get all Case feedbacks, with optional pagination
        [HttpGet]
        [Authorize(Roles = "Programme Head")]
        [SwaggerOperation(Summary = "[Programme Head] Get all case feedbacks with optional pagination",
            Description = "Lists every rating and comment students gave on closed cases, newest first, with the advisor, the student and the category. Pass page and pageSize together to page the results.")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "- Page and page size must be at least 1.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        public async Task<IActionResult> GetAll([FromQuery] int? page, [FromQuery] int? pageSize)
        {
            if (page.HasValue && pageSize.HasValue)
            {
                return Ok(await _caseFeedbackService.GetAllWithPaginationAsync(
                    page.Value,
                    pageSize.Value));
            }

            return Ok(await _caseFeedbackService.GetAll());
        }

        // Get a Case feedback by Id
        [HttpGet("{id}")]
        [Authorize(Roles = "Programme Head,Student,Academic Advisor,Wellbeing Advisor")]
        [SwaggerOperation(Summary = "[Programme Head, Student, Academic Advisor, Wellbeing Advisor] Get case feedback by Id",
            Description = "The Programme Head reads any feedback; a student reads their own; an advisor reads a rating about themself without the student's name (QC-239).")]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Case feedback not found.", typeof(ErrorResponse))]
        public async Task<IActionResult> GetById([FromRoute] Guid id)
        {
            var callerId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            var response = await _caseFeedbackService.GetByIdAsync(callerId, id);
            return Ok(response);
        }

        // Search Case feedbacks
        [HttpGet("search")]
        [Authorize(Roles = "Programme Head")]
        [SwaggerOperation(Summary = "[Programme Head] Search/Filter case feedbacks",
            Description = "Filters the feedback by advisor, case, rating (1-5) and the date it was given (fromDate/toDate, inclusive). Empty fields are ignored.")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "- One or more validation errors occurred (the errors field lists each invalid field).\n- The to date must not be before the from date.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        public async Task<IActionResult> Search([FromQuery] SearchCaseFeedbackRequest request)
        {
            var response = await _caseFeedbackService.SearchAsync(request);
            return Ok(response);
        }

        // Create a Case feedback
        [HttpPost]
        [Authorize(Roles = "Student")]
        [SwaggerOperation(Summary = "[Student] Rate a closed case",
            Description = "The student of a closed case rates it once: 1-5 stars and an optional comment (max 1000 characters). The rating is tied to the case's advisor, who is notified without the student's name.")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "- One or more validation errors occurred (the errors field lists each invalid field).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Case not found.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status409Conflict, "- A case can be rated once it is closed.\n- This case has no advisor to rate.\n- A case answered by AdviseCare AI cannot be rated.\n- You have already rated this case.", typeof(ErrorResponse))]
        public async Task<IActionResult> Create([FromBody] CreateCaseFeedbackRequest request)
        {
            var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            var response = await _caseFeedbackService.CreateAsync(studentId, request);
            return Ok(response);
        }

        // Get my Case feedbacks (Student)
        [HttpGet("me")]
        [Authorize(Roles = "Student")]
        [SwaggerOperation(Summary = "[Student] Get my case feedbacks",
            Description = "The ratings the signed-in student gave, newest first; the case page uses it to show the rating or the rating form.")]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        public async Task<IActionResult> GetMyAll()
        {
            var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            var response = await _caseFeedbackService.GetMyAllAsync(studentId);
            return Ok(response);
        }

        // Get my feedback summary (Advisor)
        [HttpGet("advisor-summary")]
        [Authorize(Roles = "Academic Advisor,Wellbeing Advisor")]
        [SwaggerOperation(Summary = "[Academic Advisor, Wellbeing Advisor] Get my feedback summary",
            Description = "The signed-in advisor's average rating, the number of ratings, and each rating with its comment and category, never the student's name (QC-239).")]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        public async Task<IActionResult> GetAdvisorSummary()
        {
            var advisorId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            var response = await _caseFeedbackService.GetAdvisorSummaryAsync(advisorId);
            return Ok(response);
        }
    }
}
