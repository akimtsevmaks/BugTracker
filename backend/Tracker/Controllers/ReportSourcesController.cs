using Microsoft.AspNetCore.Mvc;
using Tracker.DTOs;
using Tracker.Infrastructure;
using Tracker.Services;

namespace Tracker.Controllers;



[ApiController]
[Route("api/projects/{projectId:guid}/report-sources")]
[TypeFilter(typeof(AdminAuthorizationFilter))]
public sealed class ReportSourcesController(ReportSourceService reportSourceService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ReportSourceResponse>>> GetSourcesAsync(
        Guid projectId,
        CancellationToken ct = default)
    {
        var sources = await reportSourceService.GetSourcesAsync(projectId, ct);

        if (sources is null)
            return NotFound();

        return Ok(sources);
    }
    
    [HttpPost]
    public async Task<ActionResult> CreateAsync(
        Guid projectId,
        [FromBody] CreateReportSourceRequest request,
        CancellationToken ct = default)
    {
        var result = await reportSourceService.CreateAsync(projectId, User, request, ct);
        return ChangeResult(result);
    }
    
    [HttpPost("{sourceId:guid}/reset")]
    public async Task<ActionResult> ResetAsync(
        Guid projectId,
        Guid sourceId,
        CancellationToken ct = default)
    {
        var result = await reportSourceService.ResetAsync(projectId, sourceId, User, ct);
        return ChangeResult(result);
    }
    
    [HttpDelete("{sourceId:guid}/key")]
    public async Task<ActionResult> RevokeAsync(
        Guid projectId,
        Guid sourceId,
        CancellationToken ct = default)
    {
        var result = await reportSourceService.RevokeAsync(projectId, sourceId, User, ct);
        return ChangeResult(result);
    }
    
    
    private ActionResult ChangeResult(ChangeReportSourceResult result)
    {
        switch (result.Status)
        {
            case ChangeReportSourceStatus.Unauthorized:
                return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

            case ChangeReportSourceStatus.Forbidden:
                return StatusCode(403, new { status = 403, detail = "Нет прав для операции" });

            case ChangeReportSourceStatus.NotFound:
                return NotFound();

            case ChangeReportSourceStatus.AlreadyExists:
                return Conflict(new { status = 409, detail = "Конфликт истоников" });

            case ChangeReportSourceStatus.Changed when result.Key is not null:
                Response.Headers.CacheControl = "no-store";
                return Ok(new ReportSourceKeyResponse(result.Id!.Value, result.Name!, result.Key));

            default:
                return NoContent();
        }
    }
}