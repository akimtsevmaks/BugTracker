using Microsoft.AspNetCore.Mvc;
using Tracker.Data.Enums;
using Tracker.DTOs;
using Tracker.Infrastructure;
using Tracker.Services;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;

[ApiController]
[Route("api/projects/{projectId:guid}/bugs")]
public sealed class BugsController(BugService bugService, SessionService sessionService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<BugSummaryResponse>>> GetBugsAsync(
        Guid projectId, [FromQuery] ListBugsRequest request, CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);

        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        var result = await bugService.GetBugsAsync(projectId, profile, request, ct);

        // ReSharper disable once SwitchExpressionHandlesSomeKnownEnumValuesWithExceptionInDefault
        return result.Outcome switch
        {
            Outcome.Done =>
                Ok(result.Value),
            Outcome.NotFound =>
                NotFound(),
            Outcome.Forbidden =>
                StatusCode(403, new { status = 403, detail = "Нет прав для операции" }),
            _ => throw new InvalidOperationException()
        };
    }

    
    [HttpPost]
    [ProjectUpload(ProjectRole.Tester)]
    [RequestSizeLimit(ProjectUploadAttribute.MaxRequestBytes)]
    public async Task<ActionResult<CreateBugResponse>> CreateBugAsync(
        Guid projectId, [FromBody] CreateBugRequest request, CancellationToken ct = default)
    {
        var result = await bugService.CreateBugAsync(projectId, User, request, ct);

        if (result.Outcome != Outcome.Done)
            return ToActionResult(result.Outcome);

        return Ok(new CreateBugResponse(result.Id!.Value));
    }

    [HttpGet("{bugId:guid}")]
    public async Task<ActionResult<BugDetailsResponse>> GetBugDetailsAsync(
        Guid projectId, Guid bugId, CancellationToken ct = default)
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
    public async Task<ActionResult> TakeBugAsync(
        Guid projectId, Guid bugId, [FromBody] TakeBugRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.TakeBugAsync(projectId, bugId, User, request, ct));

    [HttpPost("{bugId:guid}/actions/assign")]
    public async Task<ActionResult> AssignBugAsync(
        Guid projectId, Guid bugId, [FromBody] AssignBugRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.AssignBugAsync(projectId, bugId, User, request, ct));

    [HttpPost("{bugId:guid}/actions/reassign")]
    public async Task<ActionResult> ReassignBugAsync(
        Guid projectId, Guid bugId, [FromBody] AssignBugRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.ReassignBugAsync(projectId, bugId, User, request, ct));

    [HttpPost("{bugId:guid}/actions/priority")]
    public async Task<ActionResult> ChangePriorityAsync(
        Guid projectId, Guid bugId, [FromBody] ChangeBugPriorityRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.ChangePriorityAsync(projectId, bugId, User, request, ct));

    [HttpPost("{bugId:guid}/actions/deadline")]
    public async Task<ActionResult> ChangeDeadlineAsync(
        Guid projectId, Guid bugId, [FromBody] ChangeBugDeadlineRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.ChangeDeadlineAsync(projectId, bugId, User, request, ct));

    [HttpPost("{bugId:guid}/actions/submit")]
    public async Task<ActionResult> SubmitFixAsync(
        Guid projectId, Guid bugId, [FromBody] SubmitBugFixRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.SubmitFixAsync(projectId, bugId, User, request, ct));

    [HttpPost("{bugId:guid}/actions/accept")]
    public async Task<ActionResult> AcceptFixAsync(
        Guid projectId, Guid bugId, [FromBody] AcceptBugFixRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.AcceptFixAsync(projectId, bugId, User, request, ct));

    [HttpPost("{bugId:guid}/actions/reject")]
    public async Task<ActionResult> RejectFixAsync(
        Guid projectId, Guid bugId, [FromBody] RejectBugFixRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.RejectFixAsync(projectId, bugId, User, request, ct));

    [ProjectUpload]
    [RequestSizeLimit(ProjectUploadAttribute.MaxRequestBytes)]
    [HttpPost("{bugId:guid}/comments")]
    public async Task<ActionResult<CreateCommentResponse>> CreateCommentAsync(
        Guid projectId, Guid bugId, [FromBody] CreateCommentRequest request, CancellationToken ct = default)
    {
        var result = await bugService.CreateCommentAsync(projectId, bugId, User, request, ct);

        if (result.Outcome != Outcome.Done)
            return ToActionResult(result.Outcome);

        return Ok(new CreateCommentResponse(result.Id!.Value));
    }

    [HttpPut("{bugId:guid}/comments/{commentId:guid}/pin")]
    public async Task<ActionResult> SetCommentPinnedAsync(
        Guid projectId, Guid bugId, Guid commentId,
        [FromBody] PinCommentRequest request, CancellationToken ct = default) =>
        ToActionResult(await bugService.SetCommentPinnedAsync(projectId, bugId, commentId, User, request, ct));

    private ActionResult ToActionResult(Outcome outcome) => outcome switch
    {
        Outcome.Done =>
            NoContent(),
        Outcome.SignedOut =>
            Unauthorized(new { status = 401, detail = "Не выполнен вход" }),
        Outcome.NotFound =>
            NotFound(),
        Outcome.Forbidden =>
            StatusCode(403, new { status = 403, detail = "Нет прав для операции" }),
        Outcome.InvalidAssignee =>
            BadRequest(new { status = 400, detail = "Выберите действующего разработчика этого проекта" }),
        Outcome.Conflict or Outcome.InvalidData =>
            Conflict(new { status = 409, detail = "Конфликт. Обновите карточку." }),
        _ => throw new InvalidOperationException()
    };
}