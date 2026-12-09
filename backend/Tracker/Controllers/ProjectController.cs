using Microsoft.AspNetCore.Mvc;
using Tracker.Data.Enums;
using Tracker.DTOs;
using Tracker.Infrastructure;
using Tracker.Services;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;

[ApiController]
[Route("api/projects")]
public sealed class ProjectController(ProjectService projectService, SessionService sessionService) : ControllerBase
{
    [HttpPost]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<ActionResult<CreateProjectResponse>> CreateProjectAsync(
        [FromBody] CreateProjectRequest request,
        CancellationToken ct = default)
    {
        var project = await projectService.CreateProjectAsync(request, ct);
        return Ok(project);
    }

    [HttpGet]
    public async Task<ActionResult<List<ProjectSummaryResponse>>> GetProjectsAsync(CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);

        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        var projects = await projectService.GetProjectsAsync(profile, ct);
        return Ok(projects);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProjectDetailsResponse>> GetProjectDetailsAsync(
        Guid id,
        CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);

        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        var project = await projectService.GetProjectDetailsAsync(id, profile, ct);

        if (project is null)
            return NotFound();

        return Ok(project);
    }

    [HttpPatch("{id:guid}")]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<ActionResult> UpdateProjectAsync(
        Guid id,
        [FromBody] UpdateProjectRequest request,
        CancellationToken ct = default)
    {
        var projectExists = await projectService.UpdateProjectAsync(id, request, ct);
        if (!projectExists) return NotFound();

        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<ActionResult> ArchiveProjectAsync(
        Guid id,
        CancellationToken ct = default)
    {
        var projectExists = await projectService.ArchiveProjectAsync(id, ct);
        if (!projectExists) return NotFound();

        return NoContent();
    }

    [HttpGet("{id:guid}/members")]
    public async Task<ActionResult<List<ProjectMemberResponse>>> GetProjectMembersAsync(
        Guid id,
        CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);

        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        var members = await projectService.GetMembersAsync(id, profile, ct);

        if (members is null)
            return NotFound();

        return Ok(members);
    }

    [HttpPost("{id:guid}/members")]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<ActionResult<AddProjectMemberResponse>> AddProjectMemberAsync(
        Guid id,
        [FromBody] AddProjectMemberRequest request,
        CancellationToken ct = default)
    {
        var result = await projectService.AddMemberAsync(id, request, ct);

        // ReSharper disable once SwitchExpressionHandlesSomeKnownEnumValuesWithExceptionInDefault
        return result.Outcome switch
        {
            Outcome.Done => Ok(new AddProjectMemberResponse(result.Id!.Value)),
            Outcome.NotFound => NotFound(),
            Outcome.UserNotFound => BadRequest(new { status = 400, detail = "Участник не найден" }),
            Outcome.InvalidRoles => BadRequest(new { status = 400, detail = "Выберите роли участника" }),
            Outcome.AlreadyMember => Conflict(new { status = 409, detail = "Участник уже состоит в проекте" }),
            _ => throw new InvalidOperationException()
        };
    }

    [HttpPatch("{projectId:guid}/members/{memberId:guid}")]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<ActionResult> ChangeProjectMemberRolesAsync(
        Guid projectId,
        Guid memberId,
        [FromBody] ChangeProjectMemberRolesRequest request,
        CancellationToken ct = default)
    {
        var result = await projectService.ChangeMemberRolesAsync(projectId, memberId, request, ct);
        return ToActionResult(result);
    }

    [HttpDelete("{projectId:guid}/members/{memberId:guid}")]
    [TypeFilter(typeof(AdminAuthorizationFilter))]
    public async Task<ActionResult> DeleteProjectMemberAsync(
        Guid projectId,
        Guid memberId,
        [FromQuery] bool showAllBlockers = false,
        CancellationToken ct = default)
    {
        var result = await projectService.RemoveMemberAsync(projectId, memberId, showAllBlockers, ct);
        return ToActionResult(result);
    }

    [HttpGet("{projectId:guid}/load")]
    public async Task<ActionResult<List<DeveloperWorkloadResponse>>> GetDeveloperWorkloadAsync(
        Guid projectId,
        [FromQuery] PaginationRequest request,
        CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);

        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        var result = await projectService.GetDeveloperWorkloadAsync(projectId, profile, request, ct);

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

    // ReSharper disable once SwitchExpressionHandlesSomeKnownEnumValuesWithExceptionInDefault
    private ActionResult ToActionResult(QueryResult<List<ProjectMemberTaskBlocker>> result) => result.Outcome switch
    {
        Outcome.Done =>
            NoContent(),
        Outcome.NotFound =>
            NotFound(),
        Outcome.InvalidRoles =>
            BadRequest(new { status = 400, detail = "Выберите роли участника" }),
        Outcome.HasOpenTasks =>
            Conflict(new { status = 409, detail = "У участника есть незавершенные задачи", blockers = result.Value }),
        _ => throw new InvalidOperationException()
    };
}