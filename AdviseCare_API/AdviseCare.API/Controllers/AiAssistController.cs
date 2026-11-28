using System.Security.Claims;
using AdviseCare.Application.Contracts.Requests.Ai;
using AdviseCare.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdviseCare.API.Controllers;

[Route("api/CaseMessages/ai")]
[ApiController]
[Authorize(Roles = "Academic Advisor,Wellbeing Advisor")]
public sealed class AiAssistController(IAiAssistService aiAssistService) : ControllerBase
{
    [HttpPost("suggest-reply")]
    public async Task<IActionResult> SuggestReply(
        [FromBody] SuggestReplyRequest request,
        CancellationToken cancellationToken)
    {
        var advisorId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
        return Ok(await aiAssistService.SuggestReplyAsync(
            advisorId,
            request.CaseId,
            request.Instruction,
            cancellationToken));
    }

    [HttpPost("summary")]
    public async Task<IActionResult> SummarizeThread(
        [FromBody] SummarizeThreadRequest request,
        CancellationToken cancellationToken)
    {
        var advisorId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
        return Ok(await aiAssistService.SummarizeThreadAsync(advisorId, request.CaseId, cancellationToken));
    }
}
