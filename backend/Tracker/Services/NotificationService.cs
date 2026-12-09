using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.DTOs;
using Tracker.Services.Accounts;

namespace Tracker.Services;

public sealed class NotificationService(TrackerDbContext db, SessionService sessionService)
{
    public Task<List<NotificationSummaryResponse>> GetNotificationsAsync(
        AccountProfile profile,
        PaginationRequest request,
        CancellationToken ct = default) =>
        VisibleNotifications(profile)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Skip(request.Offset ?? 0).Take(request.Limit ?? 100)
            .Select(n => new NotificationSummaryResponse(
                n.Id, n.Bug.ProjectId, n.BugId, n.Text, n.CreatedAt, n.IsRead))
            .ToListAsync(ct);

    public async Task<MarkNotificationReadStatus> MarkReadAsync(
        Guid id,
        ClaimsPrincipal principal,
        CancellationToken ct = default)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null) return MarkNotificationReadStatus.Unauthorized;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var profile = await sessionService.GetProfileForWriteAsync(session, ct);
        if (profile is null) return MarkNotificationReadStatus.Unauthorized;

        var notification = await VisibleNotifications(profile).SingleOrDefaultAsync(n => n.Id == id, ct);
        if (notification is null) return MarkNotificationReadStatus.NotFound;

        notification.MarkRead();
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return MarkNotificationReadStatus.Succeeded;
    }

    internal Task AddForRoleAsync(Bug bug, ProjectRole role, string text, DateTime createdAt, CancellationToken ct)
    {
        var recipients = db.Memberships.Where(Project.ActiveMembers(bug.ProjectId, role)).Select(m => m.User);
        return NotifyAsync(recipients, bug.Id, text, createdAt, ct);
    }

    internal Task AddForUserAsync(Guid bugId, Guid userId, string text, DateTime createdAt, CancellationToken ct) =>
        NotifyAsync(db.Users.Where(u => u.Id == userId && u.IsActive), bugId, text, createdAt, ct);

    private async Task NotifyAsync(IQueryable<User> recipients, Guid bugId, string text, DateTime createdAt, CancellationToken ct)
    {
        foreach (var recipient in await recipients.ToListAsync(ct))
            recipient.Receive(bugId, text, createdAt);
    }

    private IQueryable<Notification> VisibleNotifications(AccountProfile profile) =>
        db.Notifications.Where(n =>
            !profile.IsAdmin && n.UserId == profile.Id && !n.Bug.Project.IsArchived &&
            n.Bug.Project.Memberships.Any(m => m.UserId == profile.Id && m.IsActive));
}