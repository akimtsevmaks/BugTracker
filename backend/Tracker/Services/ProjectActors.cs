using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.Infrastructure;
using Tracker.Services.Accounts;

namespace Tracker.Services;

public sealed class ProjectActors(TrackerDbContext db, SessionService sessionService)
{
    public async Task<(Outcome Outcome, Membership? Actor)> FindAsync(
        Guid projectId,
        ClaimsPrincipal principal,
        bool includeProject,
        CancellationToken ct,
        string? lockFirst = null)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null) return (Outcome.SignedOut, null);

        var profile = await sessionService.GetProfileForWriteAsync(session, ct);

        if (profile is null) return (Outcome.SignedOut, null);
        if (profile.IsAdmin) return (Outcome.Forbidden, null);

        await TransactionAdvisoryLocks.Shared(db, $"project:{projectId}", ct);

        if (lockFirst is not null) await TransactionAdvisoryLocks.Exclusive(db, lockFirst, ct);

        IQueryable<Membership> query = includeProject ? db.Memberships.Include(m => m.Project) : db.Memberships;

        var actor = await query.SingleOrDefaultAsync(m =>
            m.ProjectId == projectId && m.UserId == profile.Id && m.IsActive && !m.Project.IsArchived, ct);

        return actor is null ? (Outcome.NotFound, null) : (Outcome.Done, actor);
    }
}