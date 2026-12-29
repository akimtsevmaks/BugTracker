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
        db.Notifications
            .Where(n => !profile.IsAdmin && n.UserId == profile.Id && !n.Bug.Project.IsArchived &&
                        n.Bug.Project.Memberships.Any(m => m.UserId == profile.Id && m.IsActive))
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Skip(request.Offset ?? 0).Take(request.Limit ?? 100)
            .Select(n => new NotificationSummaryResponse(n.Id, n.Bug.ProjectId, n.BugId, n.Text, n.CreatedAt, n.IsRead))
            .ToListAsync(ct);

    public async Task<Outcome> MarkReadAsync(
        Guid notificationId,
        ClaimsPrincipal principal,
        CancellationToken ct = default)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null) return Outcome.SignedOut;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var profile = await sessionService.GetProfileForWriteAsync(session, ct);
        if (profile is null) return Outcome.SignedOut;

        var notification = await db.Notifications
            .Where(n => !profile.IsAdmin && n.UserId == profile.Id && !n.Bug.Project.IsArchived &&
                        n.Bug.Project.Memberships.Any(m => m.UserId == profile.Id && m.IsActive))
            .SingleOrDefaultAsync(n => n.Id == notificationId, ct);

        if (notification is null) return Outcome.NotFound;

        notification.MarkRead();

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Outcome.Done;
    }

    internal async Task AddForRoleAsync(
        Bug bug,
        ProjectRole role,
        string text,
        DateTime createdAt,
        CancellationToken ct,
        Guid? memberId = null)
    {
        var recipients = await db.Memberships
            .Where(m => m.ProjectId == bug.ProjectId && m.IsActive && m.User.IsActive && (m.Roles & role) == role)
            .Where(m => memberId == null || m.Id == memberId)
            .Select(m => m.User).ToListAsync(ct);

        foreach (var recipient in recipients)
            recipient.Receive(bug.Id, text, createdAt);
    }

    internal async Task AddForUserAsync(
        Guid bugId,
        Guid userId,
        string text,
        DateTime createdAt,
        CancellationToken ct)
    {
        var recipients = await db.Users.Where(u => u.Id == userId && u.IsActive).ToListAsync(ct);

        foreach (var recipient in recipients)
            recipient.Receive(bugId, text, createdAt);
    }
}