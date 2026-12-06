using Microsoft.AspNetCore.Mvc;
using Tracker.DTOs;
using Tracker.Services;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;


[ApiController]
[Route("api/channels")]
public sealed class ChannelsController(
    ChannelSettingsService channelSettingsService,
    SessionService sessionService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ChannelSettingsResponse>>> GetChannelsAsync(
        CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);
        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        if (profile.IsAdmin)
            return StatusCode(403, new { status = 403, detail = "Нет прав для операции" });

        var channels = await channelSettingsService.GetSettingsAsync(profile.Id, ct);
        return Ok(channels);
    }
}