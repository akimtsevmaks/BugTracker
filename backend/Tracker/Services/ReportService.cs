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
                        (profile.IsAdmin || p.Memberships.Any(m => m.UserId == profile.Id && m.IsActive)))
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
                    r.Sender.User.DisplayName,
                    r.Handler != null ? r.Handler.User.DisplayName : null)).ToList())
            .SingleOrDefaultAsync(ct);
    }

    public async Task<ReportDetailsResponse?> GetReportDetailsAsync(
        Guid projectId,
        Guid reportId,
        AccountProfile profile,
        CancellationToken ct = default)
    {
        var card = await db.Reports.AsNoTracking().Include(r => r.Project)
            .Where(r => r.ProjectId == projectId && r.Id == reportId && !r.Project.IsArchived &&
                        (profile.IsAdmin || r.Project.Memberships.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(r => new
            {
                Report = r,
                BugId = r.CreatedBug != null ? (Guid?)r.CreatedBug.Id : null,
                Source = r.Sender.User.DisplayName,
                HandlerName = r.Handler != null ? r.Handler.User.DisplayName : null,
                Attachments = r.Attachments.Select(a => new ReportAttachmentResponse(a.Id, a.FileName)).ToList(),
                Viewer = r.Project.Memberships.FirstOrDefault(m => !profile.IsAdmin && m.UserId == profile.Id && m.IsActive)
            }).SingleOrDefaultAsync(ct);

        if (card is null) return null;

        var report = card.Report;
        List<string> actions = [];
        if (card.Viewer is { } viewer)
        {
            if (report.CanTake(viewer) == ReportActionStatus.Succeeded) actions.Add("take");
            if (report.CanComplete(viewer) == ReportActionStatus.Succeeded) actions.Add("complete");
            if (report.CanCreateBug(viewer, card.BugId.HasValue) == BugActionStatus.Succeeded) actions.Add("createBug");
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
            card.BugId,
            card.Source,
            card.HandlerName,
            card.Attachments,
            actions);
    }

    public async Task<CreateReportResult> CreateReportAsync(
        Guid projectId,
        ClaimsPrincipal principal,
        CreateReportRequest request,
        CancellationToken ct = default)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null)
            return new CreateReportResult(CreateReportStatus.Unauthorized);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var profile = await sessionService.GetProfileForWriteAsync(session, ct);

        if (profile is null)
            return new CreateReportResult(CreateReportStatus.Unauthorized);

        if (profile.IsAdmin)
            return new CreateReportResult(CreateReportStatus.Forbidden);

        await TransactionAdvisoryLocks.Shared(db, $"project:{projectId}", ct);

        var member = await db.Memberships.Include(m => m.Project).SingleOrDefaultAsync(
            m => m.ProjectId == projectId && m.UserId == profile.Id && m.IsActive && !m.Project.IsArchived, ct);

        if (member is null)
            return new CreateReportResult(CreateReportStatus.ProjectNotFound);

        var status = Report.Submit(member.Project, member, request.Content, request.ReproductionSteps,
            request.Files.Select(AttachmentService.CreateAttachment), out var report);
        if (report is null) return new CreateReportResult(status);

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
        var session = SessionService.ReadSession(principal);
        if (session is null)
            return ReportActionStatus.Unauthorized;
        
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var profile = await sessionService.GetProfileForWriteAsync(session, ct);

        if (profile is null)
            return ReportActionStatus.Unauthorized;

        if (profile.IsAdmin)
            return ReportActionStatus.Forbidden;

        await TransactionAdvisoryLocks.Shared(db, $"project:{projectId}", ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"report:{reportId}", ct);
        
        var member = await db.Memberships.SingleOrDefaultAsync(
            m => m.ProjectId == projectId && m.UserId == profile.Id && m.IsActive && !m.Project.IsArchived, ct);
        
        if (member is null)
            return ReportActionStatus.NotFound;

        if (!member.HasRole(ProjectRole.Tester))
            return ReportActionStatus.Forbidden;


        var report = await db.Reports.Include(r => r.Project)
            .SingleOrDefaultAsync(r => r.ProjectId == projectId && r.Id == reportId, ct);
        
        if (report is null)
            return ReportActionStatus.NotFound;
        
        var status = complete ? report.Complete(member, explanation, version) : report.Take(member, version);
        if (status != ReportActionStatus.Succeeded) return status;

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