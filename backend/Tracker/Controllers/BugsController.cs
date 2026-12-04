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
        Guid projectId, Guid bugId, [FromBody] TakeBugRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.TakeBugAsync(projectId, bugId, User, request, ct));
    
    [HttpPost("{bugId:guid}/actions/assign")]
    public async Task<IActionResult> AssignBugAsync(
        Guid projectId, Guid bugId, [FromBody] AssignBugRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.AssignBugAsync(projectId, bugId, User, request, ct));
    
    [HttpPost("{bugId:guid}/actions/reassign")]
    public async Task<IActionResult> ReassignBugAsync(
        Guid projectId, Guid bugId, [FromBody] AssignBugRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.ReassignBugAsync(projectId, bugId, User, request, ct));
    
    [HttpPost("{bugId:guid}/actions/priority")]
    public async Task<IActionResult> ChangePriorityAsync(
        Guid projectId, Guid bugId, [FromBody] ChangeBugPriorityRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.ChangePriorityAsync(projectId, bugId, User, request, ct));

    [HttpPost("{bugId:guid}/actions/deadline")]
    public async Task<IActionResult> ChangeDeadlineAsync(
        Guid projectId, Guid bugId, [FromBody] ChangeBugDeadlineRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.ChangeDeadlineAsync(projectId, bugId, User, request, ct));
    
    [HttpPost("{bugId:guid}/actions/submit")]
    public async Task<IActionResult> SubmitFixAsync(
        Guid projectId, Guid bugId, [FromBody] SubmitBugFixRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.SubmitFixAsync(projectId, bugId, User, request, ct));
    
    [HttpPost("{bugId:guid}/actions/accept")]
    public async Task<IActionResult> AcceptFixAsync(
        Guid projectId, Guid bugId, [FromBody] AcceptBugFixRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.AcceptFixAsync(projectId, bugId, User, request, ct));

    [HttpPost("{bugId:guid}/actions/reject")]
    public async Task<IActionResult> RejectFixAsync(
        Guid projectId, Guid bugId, [FromBody] RejectBugFixRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.RejectFixAsync(projectId, bugId, User, request, ct));
    
    [HttpPut("{bugId:guid}/comments/{commentId:guid}/pin")]
    public async Task<IActionResult> SetCommentPinnedAsync(
        Guid projectId, Guid bugId, Guid commentId,
        [FromBody] PinCommentRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.SetCommentPinnedAsync(projectId, bugId, commentId, User, request, ct));
    
    private IActionResult ToActionResult(BugActionStatus status) => status switch
    {
        BugActionStatus.Succeeded =>
            NoContent(),
        BugActionStatus.Unauthorized =>
            Unauthorized(new { status = 401, detail = "Не выполнен вход" }),
        BugActionStatus.NotFound =>
            NotFound(),
        BugActionStatus.Forbidden =>
            StatusCode(403, new { status = 403, detail = "Нет прав для операции" }),
        BugActionStatus.InvalidAssignee =>
            BadRequest(new { status = 400, detail = "Выберите действующего разработчика этого проекта" }),
        BugActionStatus.Conflict =>
            Conflict(new { status = 409, detail = "Конфликт. Обновите карточку." }),
        _ => throw new InvalidOperationException()
    };
}