using Microsoft.AspNetCore.Mvc;
using Tracker.Data.Enums;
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
    
    [HttpPut]
    public async Task<ActionResult> UpdateChannelsAsync(
        [FromBody] UpdateChannelSettingsRequest request,
        CancellationToken ct = default)
    {
        var result = await channelSettingsService.UpdateSettingsAsync(User, request, ct);

        return result switch
        {
            UpdateChannelSettingsStatus.Succeeded =>
                NoContent(),
            UpdateChannelSettingsStatus.Unauthorized =>
                Unauthorized(new { status = 401, detail = "Не выполнен вход" }),
            UpdateChannelSettingsStatus.Forbidden =>
                StatusCode(403, new { status = 403, detail = "Нет прав для операции" }),
            UpdateChannelSettingsStatus.InvalidSettings =>
                BadRequest(new { status = 400, detail = "Проверьте список каналов и поле enabled" }),
            UpdateChannelSettingsStatus.InvalidDestination =>
                BadRequest(new { status = 400, detail = "Укажите адрес почты для Gmail или числовой chat ID для Telegram" }),
            UpdateChannelSettingsStatus.ChannelUnavailable =>
                Conflict(new { status = 409, detail = "Канал не настроен на сервере" }),
            _ => throw new InvalidOperationException()
        };
    }
}