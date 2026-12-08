using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.DTOs;
using Tracker.Infrastructure;
using Tracker.Services.Accounts;

namespace Tracker.Services;


public sealed class NotificationService(TrackerDbContext db, SessionService sessionService)
{
    public Task<List<NotificationSummaryResponse>> GetNotificationsAsync(
        AccountProfile profile,
        PaginationRequest request,
        CancellationToken ct = default)
    {
        var offset = request.Offset ?? 0;
        var limit = request.Limit ?? 100;

        return VisibleNotifications(profile)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Skip(offset).Take(limit)
            .Select(n => new NotificationSummaryResponse(
                n.Id, n.Bug.ProjectId, n.BugId, n.Text, n.CreatedAt, n.IsRead)).ToListAsync(ct);
    }

    public async Task<MarkNotificationReadStatus> MarkReadAsync(
        Guid id,
        ClaimsPrincipal principal,
        CancellationToken ct = default)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null)
            return MarkNotificationReadStatus.Unauthorized;

        
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var profile = await sessionService.GetProfileForWriteAsync(session, ct);
        if (profile is null) return MarkNotificationReadStatus.Unauthorized;

        var updated = await VisibleNotifications(profile).Where(n => n.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);

        await transaction.CommitAsync(ct);

        return updated == 0
            ? MarkNotificationReadStatus.NotFound
            : MarkNotificationReadStatus.Succeeded;
    }
    
    internal async Task AddForRoleAsync(
        Bug bug,
        ProjectRole role,
        string text,
        DateTime createdAt,
        CancellationToken ct)
    {
        var recipientIds = await db.Members
            .Where(m => m.ProjectId == bug.ProjectId && m.IsActive && (m.Roles & (int)role) != 0)
            .Select(m => m.UserId).ToListAsync(ct);

        foreach (var userId in recipientIds)
            AddForUser(bug.Id, userId, text, createdAt);
    }
    
    internal void AddForUser(
        Guid bugId,
        Guid userId,
        string text,
        DateTime createdAt)
    {
        db.Notifications.Add(new Notification
        {
            BugId = bugId,
            UserId = userId,
            Text = text,
            CreatedAt = createdAt
        });
    }
    
    

    private IQueryable<Notification> VisibleNotifications(AccountProfile profile) =>
        db.Notifications.Where(n =>
            !profile.IsAdmin && n.UserId == profile.Id && !n.Bug.Project.IsArchived &&
            n.Bug.Project.Members.Any(m => m.UserId == profile.Id && m.IsActive));
}