using Microsoft.AspNetCore.Mvc;
using Tracker.Data.Enums;
using Tracker.DTOs;
using Tracker.Services;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;

[ApiController]
[Route("api/projects/{projectId:guid}/bugs")]
public sealed class BugsController(BugService bugService, SessionService sessionService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<BugSummaryResponse>>> GetBugsAsync(
        Guid projectId,
        [FromQuery] ListBugsRequest request,
        CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);

        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        
        var result = await bugService.GetBugsAsync(projectId, profile, request, ct);

        return result.Status switch
        {
            ListBugsStatus.ProjectNotFound =>
                NotFound(),
            ListBugsStatus.Forbidden =>
                StatusCode(403, new { status = 403, detail = "Нет прав для операции" }),
            _ => Ok(result.Bugs)
        };
    }
    
    
    [HttpGet("{bugId:guid}")]
    public async Task<ActionResult<BugDetailsResponse>> GetBugDetailsAsync(
        Guid projectId,
        Guid bugId,
        CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);
        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });
        
        var bug = await bugService.GetBugDetailsAsync(projectId, bugId, profile, ct);
        if (bug is null)
            return NotFound();

        return Ok(bug);
    }
    
    [HttpPost("{bugId:guid}/actions/take")]
    public async Task<IActionResult> TakeBugAsync(
        Guid projectId,
        Guid bugId,
        [FromBody] TakeBugRequest request,
        CancellationToken ct = default)
    {
        var status = await bugService.TakeBugAsync(projectId, bugId, User, request, ct);

        return status switch
        {
            BugActionStatus.Succeeded =>
                NoContent(),
            BugActionStatus.Unauthorized =>
                Unauthorized(new { status = 401, detail = "Не выполнен вход" }),
            BugActionStatus.NotFound =>
                NotFound(),
            BugActionStatus.Forbidden =>
                StatusCode(403, new { status = 403, detail = "Нет прав для операции" }),
            BugActionStatus.Conflict =>
                Conflict(new { status = 409, detail = "Баг изменился. Обновите карточку." }),
            _ => throw new InvalidOperationException()
        };
    }
}