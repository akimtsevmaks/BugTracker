using Microsoft.AspNetCore.Mvc;
using Tracker.Data.Enums;
using Tracker.DTOs;
using Tracker.Services;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;

[ApiController]
[Route("api/notifications")]
public sealed class NotificationsController(NotificationService notificationService, SessionService sessionService)
    : ControllerBase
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
    public async Task<ActionResult> MarkReadAsync(Guid id, CancellationToken ct = default)
    {
        var outcome = await notificationService.MarkReadAsync(id, User, ct);

        // ReSharper disable once SwitchExpressionHandlesSomeKnownEnumValuesWithExceptionInDefault
        return outcome switch
        {
            Outcome.Done =>
                NoContent(),
            Outcome.SignedOut =>
                Unauthorized(new { status = 401, detail = "Не выполнен вход" }),
            Outcome.NotFound =>
                NotFound(),
            _ => throw new InvalidOperationException()
        };
    }
}