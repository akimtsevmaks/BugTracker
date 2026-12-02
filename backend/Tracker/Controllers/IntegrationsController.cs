using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using Tracker.DTOs;
using Tracker.Infrastructure;
using Tracker.Services;

namespace Tracker.Controllers;


[ApiController]
[Route("api/integrations/projects/{projectId:guid}/reports")]
public sealed class IntegrationsController(ReportSourceService reportSourceService) : ControllerBase
{
    [HttpPost]
    [ExternalReportSource]
    public async Task<ActionResult<ReceiveExternalReportResponse>> ReceiveAsync(
        Guid projectId,
        [FromBody] ReceiveExternalReportRequest request,
        CancellationToken ct = default)
    {
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization.ToString(), out var authorization)
            || !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(authorization.Parameter))
            return Unauthorized(new { status = 401, detail = "Неверный ключ интеграции" });

        var result = await reportSourceService.ReceiveAsync(projectId, authorization.Parameter, request, ct);

        
        return result.Status switch
        {
            ReceiveExternalReportStatus.Unauthorized =>
                Unauthorized(new { status = 401, detail = "Неверный ключ интеграции" }),

            ReceiveExternalReportStatus.Conflict =>
                Conflict(new { status = 409, detail = "Репорт с таким идентификатором уже существует" }),

            _ => Ok(new ReceiveExternalReportResponse(result.ReportId!.Value))
        };
    }
}