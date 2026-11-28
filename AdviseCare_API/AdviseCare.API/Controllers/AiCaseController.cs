using System.Security.Claims;
using AdviseCare.Application.Contracts.Requests.Ai;
using AdviseCare.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdviseCare.API.Controllers;

[Route("api/ai/cases")]
[ApiController]
[Authorize]
public sealed class AiCaseController(IAiCaseService aiCaseService) : ControllerBase
{
    [HttpGet("handled")]
    [Authorize(Roles = "Programme Head")]
    public async Task<IActionResult> GetAiHandledCases()
    {
        return Ok(await aiCaseService.GetAiHandledCasesAsync());
    }

    [HttpGet("{id:guid}/suitability")]
    [Authorize(Roles = "Programme Head")]
    public async Task<IActionResult> GetSuitability([FromRoute] Guid id)
    {
        var programmeHeadId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
        return Ok(await aiCaseService.GetSuitabilityAsync(programmeHeadId, id));
    }

    [HttpPost("{id:guid}/assign")]
    [Authorize(Roles = "Programme Head")]
    public async Task<IActionResult> AssignToAi([FromRoute] Guid id, [FromBody] AssignAiCaseRequest request)
    {
        var programmeHeadId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
        await aiCaseService.AssignToAiAsync(programmeHeadId, id, request.Note);
        return Ok();
    }

    [HttpPut("{id:guid}/return")]
    [Authorize(Roles = "Programme Head")]
    public async Task<IActionResult> ReturnToHuman([FromRoute] Guid id, [FromBody] ReturnAiCaseRequest request)
    {
        var programmeHeadId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
        await aiCaseService.ReturnToHumanAsync(programmeHeadId, id, request.Reason);
        return Ok();
    }

    [HttpPost("{id:guid}/ask-for-person")]
    [Authorize(Roles = "Student")]
    public async Task<IActionResult> AskForPerson([FromRoute] Guid id)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.Sid)!);
        await aiCaseService.AskForPersonAsync(studentId, id);
        return Ok();
    }
}
