using AdviseCare.Application.Contracts.Requests.Indicator;
using AdviseCare.Application.Contracts.Responses;
using AdviseCare.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using System.Security.Claims;

namespace AdviseCare.API.Controllers
{
    // Early-support indicators (UC-61, BR-33): the Data Protection Steward defines, changes, activates and archives the rules that flag students
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Data Protection Steward")]
    public class IndicatorsController(IIndicatorService indicatorService) : ControllerBase
    {
        private readonly IIndicatorService _indicatorService = indicatorService;

        // Get all Indicators, with optional pagination
        [HttpGet]
        [SwaggerOperation(Summary = "[Data Protection Steward] Get all early-support indicators with optional pagination",
            Description = "Lists the rules, newest first, with their data attribute, comparison, threshold, severity, priority, support category, status (draft/active/archived) and how many flags they raised (open and in total). Pass page and pageSize together to page the results.")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "- Page and page size must be at least 1.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        public async Task<IActionResult> GetAll([FromQuery] int? page, [FromQuery] int? pageSize)
        {
            if (page.HasValue && pageSize.HasValue)
                return Ok(await _indicatorService.GetAllWithPaginationAsync(page.Value, pageSize.Value));

            return Ok(await _indicatorService.GetAll());
        }

        // Get an Indicator by Id
        [HttpGet("{id}")]
        [SwaggerOperation(Summary = "[Data Protection Steward] Get early-support indicator by Id",
            Description = "Retrieves one rule with its flag counts.")]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Indicator not found.", typeof(ErrorResponse))]
        public async Task<IActionResult> GetById([FromRoute] Guid id)
        {
            return Ok(await _indicatorService.GetByIdAsync(id));
        }

        // Search Indicators
        [HttpGet("search")]
        [SwaggerOperation(Summary = "[Data Protection Steward] Search early-support indicators",
            Description = "Filters: indicatorName (contains), dataAttributeId, supportCategoryId and status (draft/active/archived). Empty fields are ignored.")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "- One or more validation errors occurred (the errors field lists each invalid field).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        public async Task<IActionResult> Search([FromQuery] SearchIndicatorRequest request)
        {
            return Ok(await _indicatorService.SearchAsync(request));
        }

        // Create an Indicator
        [HttpPost]
        [SwaggerOperation(Summary = "[Data Protection Steward] Create an early-support indicator (draft)",
            Description = "Saves a rule as a draft: name (unique), description, an active data attribute, comparisonOperator and thresholdValue that fit its data type (numeric: any comparison; categorical and boolean: equal or notEqual; boolean threshold true or false), severity, priority and an active support category. A draft raises no flag.")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "- One or more validation errors occurred (the errors field lists each invalid field).\n- The data attribute '{AttributeName}' is not active.\n- The threshold does not fit the {DataType} data attribute '{AttributeName}'.\n- A {DataType} data attribute can only be compared with equal or notEqual.\n- The support category '{CategoryName}' is not active.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Data attribute not found.\n- Support category not found.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status409Conflict, "- An indicator named '{IndicatorName}' already exists.", typeof(ErrorResponse))]
        public async Task<IActionResult> Create([FromBody] CreateIndicatorRequest request)
        {
            var stewardId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            return Ok(await _indicatorService.CreateAsync(stewardId, request));
        }

        // Update an Indicator
        [HttpPut("{id}")]
        [SwaggerOperation(Summary = "[Data Protection Steward] Change an early-support indicator",
            Description = "Changes a draft or an active rule (same fields and checks as create). Changing an active rule runs the indicator flag check at once, so flags are raised or cleared for the new rule; raisedCount and clearedCount report it.")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "- One or more validation errors occurred (the errors field lists each invalid field).\n- The threshold does not fit the {DataType} data attribute '{AttributeName}'.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Indicator not found.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status409Conflict, "- An archived indicator cannot be changed.\n- An indicator named '{IndicatorName}' already exists.", typeof(ErrorResponse))]
        public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] UpdateIndicatorRequest request)
        {
            var stewardId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            return Ok(await _indicatorService.UpdateAsync(stewardId, id, request));
        }

        // Activate an Indicator
        [HttpPut("{id}/activate")]
        [SwaggerOperation(Summary = "[Data Protection Steward] Activate a draft early-support indicator",
            Description = "draft -> active. The indicator flag check runs at once over every enrolled student's latest value (inside the server, no ACCESSLOGS row) and the Programme Heads are notified of new flags; raisedCount and clearedCount report it.")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "- The data attribute '{AttributeName}' is not active.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Indicator not found.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status409Conflict, "- Only a draft indicator can be activated.", typeof(ErrorResponse))]
        public async Task<IActionResult> Activate([FromRoute] Guid id)
        {
            var stewardId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            return Ok(await _indicatorService.ActivateAsync(stewardId, id));
        }

        // Archive an Indicator
        [HttpPut("{id}/archive")]
        [SwaggerOperation(Summary = "[Data Protection Steward] Archive an early-support indicator",
            Description = "draft or active -> archived. The rule raises no new flags; the flags it already raised are kept (an open one is cleared at the next check).")]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Indicator not found.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status409Conflict, "- This indicator is already archived.", typeof(ErrorResponse))]
        public async Task<IActionResult> Archive([FromRoute] Guid id)
        {
            var stewardId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            return Ok(await _indicatorService.ArchiveAsync(stewardId, id));
        }
    }
}
