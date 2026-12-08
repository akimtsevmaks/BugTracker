using System.Globalization;
using System.Net.Mail;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.DTOs;
using Tracker.Infrastructure;
using Tracker.Services.Accounts;

namespace Tracker.Services;

public sealed class ChannelSettingsService(
    TrackerDbContext db,
    IConfiguration configuration,
    SessionService sessionService)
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
            ToResponse(ChannelType.Telegram, IsAvailable(ChannelType.Telegram)),
            ToResponse(ChannelType.Gmail, IsAvailable(ChannelType.Gmail))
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
    
    public async Task<UpdateChannelSettingsStatus> UpdateSettingsAsync(
        ClaimsPrincipal principal,
        UpdateChannelSettingsRequest request,
        CancellationToken ct = default)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null)
            return UpdateChannelSettingsStatus.Unauthorized;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var profile = await sessionService.GetProfileForWriteAsync(session, ct);
        if (profile is null)
            return UpdateChannelSettingsStatus.Unauthorized;

        if (profile.IsAdmin)
            return UpdateChannelSettingsStatus.Forbidden;

        if (request.Channels is null || request.Channels.Length > 2)
            return UpdateChannelSettingsStatus.InvalidSettings;

        var changes = new Dictionary<ChannelType, (bool Enabled, string Destination)>();

        foreach (var item in request.Channels)
        {
            if (item?.Enabled is not { } enabled)
                return UpdateChannelSettingsStatus.InvalidSettings;

            ChannelType? type = item.Channel switch
            {
                nameof(ChannelType.Telegram) => ChannelType.Telegram,
                nameof(ChannelType.Gmail) => ChannelType.Gmail,
                _ => null
            };
    
            if (type is null)
                return UpdateChannelSettingsStatus.InvalidSettings;

            var destination = item.Destination?.Trim() ?? "";

            if (!changes.TryAdd(type.Value, (enabled, destination)))
                return UpdateChannelSettingsStatus.InvalidSettings;

            // ReSharper disable once ConvertIfStatementToSwitchStatement
            if ((enabled || destination.Length > 0) && !IsValidDestination(type.Value, destination))
                return UpdateChannelSettingsStatus.InvalidDestination;

            if (enabled && !IsAvailable(type.Value))
                return UpdateChannelSettingsStatus.ChannelUnavailable;
        }

        if (changes.Count == 0)
            return UpdateChannelSettingsStatus.Succeeded;

        await TransactionAdvisoryLocks.Exclusive(db, $"channels:{profile.Id}", ct);

        var saved = await db.Channels
            .Where(c => c.UserId == profile.Id)
            .ToDictionaryAsync(c => c.Type, ct);

        foreach (var (type, change) in changes)
        {
            if (!saved.TryGetValue(type, out var row))
            {
                // ReSharper disable once MergeIntoPattern
                if (!change.Enabled && change.Destination.Length == 0)
                    continue;

                row = new Channel { UserId = profile.Id, Type = type };
                db.Channels.Add(row);
            }

            row.Enabled = change.Enabled;
            row.Destination = change.Destination;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return UpdateChannelSettingsStatus.Succeeded;
    }

    private bool IsAvailable(ChannelType type)
    {
        if (type == ChannelType.Telegram)
            return !string.IsNullOrWhiteSpace(configuration["TELEGRAM_BOT_TOKEN"]);

        var smtpUser = configuration["SMTP_USER"];

        return type == ChannelType.Gmail &&
               !string.IsNullOrWhiteSpace(smtpUser) &&
               !string.IsNullOrWhiteSpace(configuration["SMTP_PASSWORD"]) &&
               MailAddress.TryCreate(configuration["SMTP_FROM"] ?? smtpUser, out _);
    }

    private static bool IsValidDestination(ChannelType type, string destination)
    {
        if (destination.Length == 0 || destination.Any(char.IsControl))
            return false;

        return type switch
        {
            ChannelType.Telegram =>
                long.TryParse(destination, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var chatId) && chatId != 0,

            ChannelType.Gmail =>
                destination.Length <= 254 && MailAddress.TryCreate(destination, out var address) && address.Address == destination,

            _ => false
        };
    }
}