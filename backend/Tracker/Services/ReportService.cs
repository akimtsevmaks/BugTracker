using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.DTOs;

namespace Tracker.Services;

public sealed class ReportService(TrackerDbContext db)
{
    public async Task<List<ReportSummaryResponse>?> GetReportAsync(
        Guid projectId,
        AccountProfile profile,
        int offset,
        int limit,
        ReportState[]? state,
        CancellationToken ct = default)
    {
        return await db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId && !p.IsArchived &&
                        (profile.IsAdmin || p.Members.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(p => p.Reports.Where(r => state == null || state.Length == 0 || Enumerable.Contains(state, r.State))
                .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
                .Skip(offset).Take(limit)
                .Select(r => new ReportSummaryResponse(
                    r.Id,
                    r.Content,
                    r.State,
                    r.CreatedAt,
                    r.HandlerId,
                    r.Version,
                    r.ReportSource != null ? r.ReportSource.Name : r.MemberNavigation!.User.DisplayName,
                    r.Member != null ? r.Member.User.DisplayName : null))
                .ToList()).SingleOrDefaultAsync(ct);
    }
}