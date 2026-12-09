using Microsoft.AspNetCore.Mvc;
using Tracker.Data.Enums;
using Tracker.DTOs;
using Tracker.Infrastructure;
using Tracker.Services;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;

[ApiController]
[Route("api/projects/{projectId:guid}/reports")]
public sealed class ReportsController(ReportService reportService, SessionService sessionService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ReportSummaryResponse>>> GetReportAsync(
        Guid projectId,
        [FromQuery] ListReportsRequest request,
        CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);
        
        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        var reports = await reportService.GetReportAsync(projectId, profile, request, ct);

        if (reports is null)
            return NotFound();

        return Ok(reports);
    }

    [HttpGet("{reportId:guid}")]
    public async Task<ActionResult<ReportDetailsResponse>> GetReportDetailsAsync(
        Guid projectId,
        Guid reportId,
        CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);
        
        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        var report = await reportService.GetReportDetailsAsync(projectId, reportId, profile, ct);

        if (report is null)
            return NotFound();

        return Ok(report);
    }

    [HttpPost]
    [ProjectUpload(ProjectRole.Developer)]
    [RequestSizeLimit(ProjectUploadAttribute.MaxRequestBytes)]
    public async Task<ActionResult<CreateReportResponse>> CreateReportAsync(
        Guid projectId,
        [FromBody] CreateReportRequest request,
        CancellationToken ct = default)
    {
        var result = await reportService.CreateReportAsync(projectId, User, request, ct);

        return result.Status switch
        {
            CreateReportStatus.Unauthorized =>
                Unauthorized(new { status = 401, detail = "Не выполнен вход" }),

            CreateReportStatus.ProjectNotFound =>
                NotFound(),

            CreateReportStatus.Forbidden =>
                StatusCode(403, new { status = 403, detail = "Нет прав для операции" }),

            CreateReportStatus.InvalidInput =>
                BadRequest(new { status = 400, detail = "Введите описание репорта и шаги воспроизведения" }),

            _ => Ok(new CreateReportResponse(result.ReportId!.Value))
        };
    }

    [HttpPost("{reportId:guid}/actions/take")]
    public async Task<ActionResult> TakeReportAsync(
        Guid projectId,
        Guid reportId,
        [FromBody] TakeReportRequest request,
        CancellationToken ct = default)
    {
        var result = await reportService.TakeReportAsync(projectId, reportId, User, request, ct);
        
        return result switch
        {
            ReportActionStatus.Unauthorized =>
                Unauthorized(new { status = 401, detail = "Не выполнен вход" }),

            ReportActionStatus.NotFound =>
                NotFound(),

            ReportActionStatus.Forbidden =>
                StatusCode(403, new { status = 403, detail = "Нет прав для операции" }),

            ReportActionStatus.Conflict =>
                Conflict(new { status = 409, detail = "Конфликт состояний репорта" }),

            _ => NoContent()
        };
    }

    [HttpPost("{reportId:guid}/actions/complete")]
    public async Task<ActionResult> CompleteReportAsync(
        Guid projectId,
        Guid reportId,
        [FromBody] CompleteReportRequest request,
        CancellationToken ct = default)
    {
        var result = await reportService.CompleteReportAsync(projectId, reportId, User, request, ct);
        
        return result switch
        {
            ReportActionStatus.Unauthorized =>
                Unauthorized(new { status = 401, detail = "Не выполнен вход" }),

            ReportActionStatus.NotFound =>
                NotFound(),

            ReportActionStatus.Forbidden =>
                StatusCode(403, new { status = 403, detail = "Нет прав для операции" }),

            ReportActionStatus.Conflict =>
                Conflict(new { status = 409, detail = "Конфликт состояний репорта" }),

            _ => NoContent()
        };
    }
}