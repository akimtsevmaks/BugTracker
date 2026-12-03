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

public sealed class ReportService(TrackerDbContext db, SessionService sessionService)
{
    public async Task<List<ReportSummaryResponse>?> GetReportAsync(
        Guid projectId,
        AccountProfile profile,
        ListReportsRequest request,
        CancellationToken ct = default)
    {
        var offset = request.Offset ?? 0;
        var limit = request.Limit ?? 100;
        var states = request.States ?? [ReportState.NotProcessed];

        return await db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId && !p.IsArchived &&
                        (profile.IsAdmin || p.Members.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(p => p.Reports
                .Where(r => states.Length == 0 || Enumerable.Contains(states, r.State))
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
                    r.Member != null ? r.Member.User.DisplayName : null)).ToList())
            .SingleOrDefaultAsync(ct);
    }

    public async Task<ReportDetailsResponse?> GetReportDetailsAsync(
        Guid projectId,
        Guid reportId,
        AccountProfile profile,
        CancellationToken ct = default)
    {
        var report = await db.Reports.AsNoTracking()
            .Where(r => r.ProjectId == projectId && r.Id == reportId && !r.Project.IsArchived &&
                        (profile.IsAdmin || r.Project.Members.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(r => new
            {
                r.Id,
                r.Content,
                r.ReproductionSteps,
                r.State,
                r.CreatedAt,
                r.HandlerId,
                r.Explanation,
                r.Version,
                BugId = r.Bugs.Select(b => (Guid?)b.Id).FirstOrDefault(),
                Source = r.ReportSource != null ? r.ReportSource.Name : r.MemberNavigation!.User.DisplayName,
                HandlerName = r.Member != null ? r.Member.User.DisplayName : null,
                Attachments = r.Attachments.Select(a => new ReportAttachmentResponse(a.Id, a.FileName)).ToList(),
                Viewer = r.Project.Members.Where(m => m.UserId == profile.Id && m.IsActive)
                    .Select(m => new { m.Id, m.Roles }).FirstOrDefault()
            }).SingleOrDefaultAsync(ct);

        if (report is null) return null;

        List<string> actions = [];

        
        // ReSharper disable once InvertIf
        if (!profile.IsAdmin && report.Viewer is not null && (report.Viewer.Roles & (int)ProjectRole.Tester) != 0)
        {
            // ReSharper disable once ConvertIfStatementToSwitchStatement
            if (report.State == ReportState.NotProcessed)
                actions.Add("take");

            // ReSharper disable once InvertIf
            if (report.State == ReportState.InProcessing && report.HandlerId == report.Viewer.Id)
            {
                actions.Add("complete");

                if (report.BugId is null)
                    actions.Add("createBug");
            }
        }

        return new ReportDetailsResponse(
            report.Id,
            report.Content,
            report.ReproductionSteps,
            report.State,
            report.CreatedAt,
            report.HandlerId,
            report.Explanation,
            report.Version,
            report.BugId,
            report.Source,
            report.HandlerName,
            report.Attachments,
            actions);
    }

    public async Task<CreateReportResult> CreateReportAsync(
        Guid projectId,
        ClaimsPrincipal principal,
        CreateReportRequest request,
        CancellationToken ct = default)
    {
        var profileKind = principal.FindFirstValue("profile_kind");

        if (principal.Identity?.IsAuthenticated != true || profileKind is not ("user" or "admin") ||
            !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return new CreateReportResult(CreateReportStatus.Unauthorized);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Shared(db, $"account:{profileKind}:{userId}", ct);

        var profile = await sessionService.GetCurrentProfileAsync(principal, ct);

        if (profile is null)
            return new CreateReportResult(CreateReportStatus.Unauthorized);

        if (profile.IsAdmin)
            return new CreateReportResult(CreateReportStatus.Forbidden);

        await TransactionAdvisoryLocks.Shared(db, $"project:{projectId}", ct);

        var member = await db.Members.SingleOrDefaultAsync(
            m => m.ProjectId == projectId && m.UserId == profile.Id && m.IsActive && !m.Project.IsArchived, ct);

        if (member is null)
            return new CreateReportResult(CreateReportStatus.ProjectNotFound);

        if ((member.Roles & (int)ProjectRole.Developer) == 0)
            return new CreateReportResult(CreateReportStatus.Forbidden);

        var report = new Report
        {
            ProjectId = projectId,
            SenderId = member.Id,
            Content = request.Content!.Trim(),
            ReproductionSteps = request.ReproductionSteps!.Trim(),
            State = ReportState.NotProcessed
        };

        db.Reports.Add(report);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        
        return new CreateReportResult(CreateReportStatus.Created, report.Id);
    }

    public async Task<ReportActionStatus> TakeReportAsync(
        Guid projectId,
        Guid reportId,
        ClaimsPrincipal principal,
        TakeReportRequest request,
        CancellationToken ct = default) =>
        await ChangeReportStateAsync(
            projectId,
            reportId,
            principal,
            request.Version,
            false,
            null,
            ct);

    public async Task<ReportActionStatus> CompleteReportAsync(
        Guid projectId,
        Guid reportId,
        ClaimsPrincipal principal,
        CompleteReportRequest request,
        CancellationToken ct = default) =>
        await ChangeReportStateAsync(
            projectId,
            reportId,
            principal,
            request.Version,
            true,
            request.Explanation,
            ct);


    private async Task<ReportActionStatus> ChangeReportStateAsync(
        Guid projectId,
        Guid reportId,
        ClaimsPrincipal principal,
        int? version,
        bool complete,
        string? explanation,
        CancellationToken ct)
    {
        var profileKind = principal.FindFirstValue("profile_kind");

        if (principal.Identity?.IsAuthenticated != true || profileKind is not ("user" or "admin") ||
            !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return ReportActionStatus.Unauthorized;
        
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Shared(db, $"account:{profileKind}:{userId}", ct);
        
        
        var profile = await sessionService.GetCurrentProfileAsync(principal, ct);

        if (profile is null)
            return ReportActionStatus.Unauthorized;

        if (profile.IsAdmin)
            return ReportActionStatus.Forbidden;

        await TransactionAdvisoryLocks.Shared(db, $"project:{projectId}", ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"report:{reportId}", ct);
        
        var member = await db.Members.SingleOrDefaultAsync(
            m => m.ProjectId == projectId && m.UserId == profile.Id && m.IsActive && !m.Project.IsArchived, ct);
        
        if (member is null)
            return ReportActionStatus.NotFound;

        if ((member.Roles & (int)ProjectRole.Tester) == 0)
            return ReportActionStatus.Forbidden;


        var report = await db.Reports.SingleOrDefaultAsync(r => r.ProjectId == projectId && r.Id == reportId, ct);
        
        if (report is null)
            return ReportActionStatus.NotFound;
        
        if (version.HasValue && version.Value != report.Version)
            return ReportActionStatus.Conflict;


        if (complete)
        {
            if (report.State != ReportState.InProcessing || report.HandlerId != member.Id)
                return ReportActionStatus.Conflict;

            report.State = ReportState.Processed;
            report.Explanation = string.IsNullOrWhiteSpace(explanation) ? null : explanation.Trim();
        }
        else
        {
            if (report.State != ReportState.NotProcessed)
                return ReportActionStatus.Conflict;
            
            report.HandlerId = member.Id;
            report.State = ReportState.InProcessing;
        }

        report.Version++;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ReportActionStatus.Conflict;
        }

        await transaction.CommitAsync(ct);

        return ReportActionStatus.Succeeded;
    }
}