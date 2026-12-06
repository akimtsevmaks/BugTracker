using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.DTOs;

namespace Tracker.Services;

public sealed class ChannelSettingsService(
    TrackerDbContext db,
    IConfiguration configuration)
{
    public async Task<List<ChannelSettingsResponse>> GetSettingsAsync(
        Guid userId,
        CancellationToken ct = default)
    {
        var saved = await db.Channels
            .Where(c => c.UserId == userId)
            .Select(c => new { c.Type, c.Enabled, c.Destination })
            .ToDictionaryAsync(c => c.Type, ct);

        var telegramAvailable =
            !string.IsNullOrWhiteSpace(configuration["TELEGRAM_BOT_TOKEN"]);

        var smtpUser = configuration["SMTP_USER"];
        var gmailAvailable =
            !string.IsNullOrWhiteSpace(smtpUser) &&
            !string.IsNullOrWhiteSpace(configuration["SMTP_PASSWORD"]) &&
            MailAddress.TryCreate(configuration["SMTP_FROM"] ?? smtpUser, out _);

        return
        [
            ToResponse(ChannelType.Telegram, telegramAvailable),
            ToResponse(ChannelType.Gmail, gmailAvailable)
        ];

        ChannelSettingsResponse ToResponse(ChannelType type, bool available)
        {
            saved.TryGetValue(type, out var row);

            return new ChannelSettingsResponse(
                type.ToString(),
                available,
                row?.Enabled ?? false,
                row?.Destination ?? "");
        }
    }
}