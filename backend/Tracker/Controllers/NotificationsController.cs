using Microsoft.AspNetCore.Mvc;
using Tracker.Data.Enums;
using Tracker.DTOs;
using Tracker.Services;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;


[ApiController]
[Route("api/notifications")]
public sealed class NotificationsController(
    NotificationService notificationService,
    SessionService sessionService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<NotificationSummaryResponse>>> GetNotificationsAsync(
        [FromQuery] PaginationRequest request,
        CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);
        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        var notifications = await notificationService.GetNotificationsAsync(profile, request, ct);
        return Ok(notifications);
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkReadAsync(Guid id, CancellationToken ct = default)
    {
        var status = await notificationService.MarkReadAsync(id, User, ct);

        return status switch
        {
            MarkNotificationReadStatus.Succeeded =>
                NoContent(),
            MarkNotificationReadStatus.Unauthorized =>
                Unauthorized(new { status = 401, detail = "Не выполнен вход" }),
            MarkNotificationReadStatus.NotFound =>
                NotFound(),
            _ => throw new InvalidOperationException()
        };
    }
}