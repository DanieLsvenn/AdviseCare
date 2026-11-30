using AdviseCare.Application.Contracts.Requests.AiAssist;
using AdviseCare.Application.Contracts.Responses;
using AdviseCare.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using System.Security.Claims;

namespace AdviseCare.API.Controllers
{
    // AI help in the case thread (C5.2): a reply draft or a thread summary for the case's current advisor; nothing is posted or saved
    [Route("api/CaseMessages/ai")]
    [ApiController]
    [Authorize(Roles = "Academic Advisor,Wellbeing Advisor")]
    public class AiAssistController(IAiAssistService aiAssistService) : ControllerBase
    {
        private readonly IAiAssistService _aiAssistService = aiAssistService;

        // Suggest a reply
        [HttpPost("suggest-reply")]
        [SwaggerOperation(Summary = "[Academic Advisor, Wellbeing Advisor] Ask AdviseCare AI for a reply draft",
            Description = "The case's current advisor gets a draft reply (draftText) built from the last 20 messages of the thread, redacted (no names, emails, student codes, phone numbers, files or data attribute values), with an optional instruction (max 300 characters, e.g. \"make it shorter\"). " +
                "Nothing is posted: edit the draft and send it with POST /api/CaseMessages including aiRequestId, so the message is marked aiAssisted. The read is logged in ACCESSLOGS and the call in AIREQUESTS.")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "- One or more validation errors occurred (the errors field lists each invalid field).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.\n- Only the case's current advisor can use AI help.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Case not found.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status409Conflict, "- The case is closed.\n- There are no messages to reply to yet.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status503ServiceUnavailable, "- AI help is not available right now; please try again later.", typeof(ErrorResponse))]
        public async Task<IActionResult> SuggestReply([FromBody] SuggestReplyAiAssistRequest request)
        {
            var advisorId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            var response = await _aiAssistService.SuggestReplyAsync(advisorId, request);
            return Ok(response);
        }

        // Summarize the thread
        [HttpPost("summary")]
        [SwaggerOperation(Summary = "[Academic Advisor, Wellbeing Advisor] Ask AdviseCare AI for a thread summary",
            Description = "The case's current advisor gets a short summary (summaryText) of the redacted thread: the student's question, the advice already given and what is still open. It is shown to the advisor only and never saved. " +
                "The read is logged in ACCESSLOGS and the call in AIREQUESTS.")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "- One or more validation errors occurred (the errors field lists each invalid field).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status401Unauthorized, "- No valid sign-in token (missing, expired, or its session was ended).", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status403Forbidden, "- Your role cannot use this route.\n- Only the case's current advisor can use AI help.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "- Case not found.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status409Conflict, "- The case is closed.\n- There are no messages to summarise yet.", typeof(ErrorResponse))]
        [SwaggerResponse(StatusCodes.Status503ServiceUnavailable, "- AI help is not available right now; please try again later.", typeof(ErrorResponse))]
        public async Task<IActionResult> Summarize([FromBody] SummarizeAiAssistRequest request)
        {
            var advisorId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
            var response = await _aiAssistService.SummarizeAsync(advisorId, request);
            return Ok(response);
        }
    }
}
