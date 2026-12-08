using AdviseCare.Application.Contracts.Requests.AiCase;
using AdviseCare.Application.Contracts.Responses;
using AdviseCare.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using System.Security.Claims;

namespace AdviseCare.API.Controllers
{
    // AI advisor as a backup (C5.3): the Programme Head checks and hands a simple academic case to AdviseCare AI and can take it back;
    // the student can ask for a person at any time
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Programme Head,Student")]
    public class AiCasesController(IAiCaseService aiCaseService, ICaseService caseService) : ControllerBase
    {
        private readonly IAiCaseService _aiCaseService = aiCaseService;
        private readonly ICaseService _caseService = caseService;

        // Get all Cases handled by AdviseCare AI
        [HttpGet]
        [Authorize(Roles = "Programme Head")]
        [SwaggerOperation(Summary = "[Programme Head] Get all cases handled by AdviseCare AI",
            Description = "The cases that are not closed and whose advisor is the AdviseCare AI account, newest first, with the student, the category, the request reason and the stage.")]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        public async Task<IActionResult> GetAll()
        {
            return Ok(await _aiCaseService.GetAll());
        }

        // Get the AI suitability of a Case
        [HttpGet("{id}/suitability")]
        [Authorize(Roles = "Programme Head")]
        [SwaggerOperation(Summary = "[Programme Head] Check whether a case can be handed to AdviseCare AI",
            Description = "Returns every rule with passed and, when it failed, the reason: providerConfigured, caseOpen, caseUnassigned, academicCategory (academic and SUPPORTCATEGORIES.isAiEligible), notHighPriority (priority not high/urgent, severity not high/critical), " +
                "noCrisisContent (request reason and thread), noEmergencyAccess, noExternalReferral, noInternalReferral, noPendingTakeOn and notPreviouslyReturned. isSuitable is true when all pass. The thread scan is logged in ACCESSLOGS.")]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Case not found.", typeof(ErrorResponse))]
        public async Task<IActionResult> GetSuitability([FromRoute] Guid id)
        {
            var programmeHeadId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            var response = await _aiCaseService.GetSuitabilityAsync(programmeHeadId, id);
            return Ok(response);
        }

        // Assign a Case to AdviseCare AI
        [HttpPut("{id}/assign")]
        [Authorize(Roles = "Programme Head")]
        [SwaggerOperation(Summary = "[Programme Head] Hand a suitable case to AdviseCare AI",
            Description = "Only when every suitability rule passes. The case's advisor becomes the AdviseCare AI account and the stage assigned (a stage history row keeps the optional note, max 500 characters); pending take-on requests are cancelled. " +
                "The student and every Programme Head are notified. From then on each student message gets an AI reply labelled ai, unless the safety stop returns the case to the queue.")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "- One or more validation errors occurred (the errors field lists each invalid field).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Case not found.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status409Conflict, "- This case is not suitable for AI: (the reasons of the failed rules).\n- The AdviseCare AI account is missing; run the database script.", typeof(ErrorResponse))]
        public async Task<IActionResult> Assign([FromRoute] Guid id, [FromBody] AssignAiCaseRequest request)
        {
            var programmeHeadId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            var response = await _aiCaseService.AssignAsync(programmeHeadId, id, request);
            return Ok(response);
        }

        // Return a Case from AdviseCare AI to the matching queue
        [HttpPut("{id}/return")]
        [Authorize(Roles = "Programme Head")]
        [SwaggerOperation(Summary = "[Programme Head] Return an AI-handled case to a person",
            Description = "The AI stops replying; the case has no advisor again, goes back to stage pending (with the reason, max 500 characters, in its stage history) and to the matching queue, and can never be handed to the AI again (aiReturnedAt). " +
                "The student and every Programme Head are notified.")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "- One or more validation errors occurred (the errors field lists each invalid field).\n- A reason is required to return the case to a person.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Case not found.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status409Conflict, "- This case is not currently assigned to AdviseCare AI.", typeof(ErrorResponse))]
        public async Task<IActionResult> Return([FromRoute] Guid id, [FromBody] ReturnAiCaseRequest request)
        {
            var programmeHeadId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            var response = await _aiCaseService.ReturnAsync(programmeHeadId, id, request);
            return Ok(response);
        }

        // Close an AI-handled case after reviewing the student and AI conversation
        [HttpPut("{id}/close")]
        [Authorize(Roles = "Programme Head")]
        [SwaggerOperation(Summary = "[Programme Head] Close an AI-handled case",
            Description = "Closes only a case currently assigned to AdviseCare AI, records the reason and Programme Head in case history, cancels open meet-ups and notifies the student. Review the conversation before closing.")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "- A reason is required and cannot exceed 500 characters.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Case not found.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status409Conflict, "- The case is not currently handled by AdviseCare AI or is already closed.", typeof(ErrorResponse))]
        public async Task<IActionResult> Close([FromRoute] Guid id, [FromBody] CloseAiCaseRequest request)
        {
            var programmeHeadId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            return Ok(await _caseService.CloseAiHandledCaseAsync(programmeHeadId, id, request.Reason));
        }

        // Ask for a person on an AI-handled Case
        [HttpPut("{id}/ask-for-person")]
        [Authorize(Roles = "Student")]
        [SwaggerOperation(Summary = "[Student] Ask for a person instead of AdviseCare AI",
            Description = "The student of an AI-handled case returns it to the matching queue at once (same effect as the Programme Head's return, reason \"The student asked for a person.\"). Writing \"talk to a person\" or similar in the thread does the same.")]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Case not found.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status409Conflict, "- This case is not currently assigned to AdviseCare AI.", typeof(ErrorResponse))]
        public async Task<IActionResult> AskForPerson([FromRoute] Guid id)
        {
            var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            var response = await _aiCaseService.AskForPersonAsync(studentId, id);
            return Ok(response);
        }
    }
}
