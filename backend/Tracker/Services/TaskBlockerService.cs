using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.DTOs;

namespace Tracker.Services;

public sealed class TaskBlockerService(TrackerDbContext db)
{
    public async Task<List<ProjectMemberTaskBlocker>> FindAsync(
        Guid projectId,
        Guid memberId,
        ProjectRole roles,
        bool showAll,
        CancellationToken ct)
    {
        List<ProjectMemberTaskBlocker> blockers = [];

        if ((roles & ProjectRole.Developer) != 0)
        {
            var query = db.Bugs.AsNoTracking()
                .Where(b => b.ProjectId == projectId && b.AssigneeId == memberId &&
                            (b.State == BugState.InWork || b.State == BugState.OnReview))
                .OrderBy(b => b.Id).AsQueryable();

            if (!showAll) query = query.Take(5);

            var bugs = await query.Select(b => new { b.Id, b.Title, b.State }).ToListAsync(ct);

            blockers.AddRange(bugs.Select(b => new ProjectMemberTaskBlocker("bug", b.Id, b.Title, b.State.ToString())));
        }

        // ReSharper disable once InvertIf
        if ((roles & ProjectRole.Tester) != 0)
        {
            var query = db.Reports.AsNoTracking()
                .Where(r => r.ProjectId == projectId && r.HandlerId == memberId && r.State == ReportState.InProcessing)
                .OrderBy(r => r.Id).AsQueryable();

            if (!showAll) query = query.Take(5);

            var reports = await query
                .Select(r => new { r.Id, Title = r.Content.Substring(0, Math.Min(r.Content.Length, 128)), r.State })
                .ToListAsync(ct);

            blockers.AddRange(reports.Select(r =>
                new ProjectMemberTaskBlocker("report", r.Id, r.Title, r.State.ToString())));
        }

        return blockers;
    }
}