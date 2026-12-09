using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.DTOs;

namespace Tracker.Services;

public sealed class ReportService(TrackerDbContext db, ProjectActors projectActors)
{
    public Task<List<ReportSummaryResponse>?> GetReportsAsync(
        Guid projectId,
        AccountProfile profile,
        ListReportsRequest request,
        CancellationToken ct = default)
    {
        var states = request.States ?? [ReportState.NotProcessed];

        return db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId && !p.IsArchived &&
                        (profile.IsAdmin || p.Memberships.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(p => p.Reports
                .Where(r => states.Length == 0 || Enumerable.Contains(states, r.State))
                .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
                .Skip(request.Offset ?? 0).Take(request.Limit ?? 100)
                .Select(r => new ReportSummaryResponse(
                    r.Id,
                    r.Content,
                    r.State,
                    r.CreatedAt,
                    r.HandlerId,
                    r.Version,
                    r.Sender.User.DisplayName,
                    r.Handler != null ? r.Handler.User.DisplayName : null))
                .ToList()).SingleOrDefaultAsync(ct);
    }

    public async Task<ReportDetailsResponse?> GetReportDetailsAsync(
        Guid projectId,
        Guid reportId,
        AccountProfile profile,
        CancellationToken ct = default)
    {
        var card = await db.Reports.AsNoTracking()
            .Where(r => r.ProjectId == projectId && r.Id == reportId && !r.Project.IsArchived &&
                        (profile.IsAdmin || r.Project.Memberships.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(r => new
            {
                Report = r,
                BugId = r.CreatedBug != null ? (Guid?)r.CreatedBug.Id : null,
                SenderName = r.Sender.User.DisplayName,
                HandlerName = r.Handler != null ? r.Handler.User.DisplayName : null,
                Attachments = r.Attachments.Select(a => new ReportAttachmentResponse(a.Id, a.FileName)).ToList(),
                Member = r.Project.Memberships.FirstOrDefault(m => !profile.IsAdmin && m.UserId == profile.Id && m.IsActive)
            }).SingleOrDefaultAsync(ct);

        if (card is null) return null;

        var report = card.Report;
        List<string> actions = [];

        // ReSharper disable once InvertIf
        if (card.Member is { } member && member.HasRole(ProjectRole.Tester))
        {
            if (report.CanTake()) actions.Add("take");
            if (report.CanComplete(member)) actions.Add("complete");
            if (report.CanCreateBug(member, card.BugId.HasValue)) actions.Add("createBug");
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
            card.SenderName,
            card.HandlerName,
            card.Attachments,
            actions);
    }

    public async Task<CommandResult> CreateReportAsync(
        Guid projectId,
        ClaimsPrincipal principal,
        CreateReportRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (access, sender) = await projectActors.FindAsync(projectId, principal, true, ct);

        if (sender is null) return new CommandResult(access);
        if (!sender.HasRole(ProjectRole.Developer)) return new CommandResult(Outcome.Forbidden);

        var outcome = Report.Submit(sender.Project, sender, request.Content, request.ReproductionSteps,
            AttachmentService.CreateAttachments(request.Files), out var report);

        if (report is null) return new CommandResult(outcome);

        db.Reports.Add(report);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new CommandResult(Outcome.Done, report.Id);
    }

    public async Task<Outcome> TakeReportAsync(
        Guid projectId,
        Guid reportId,
        ClaimsPrincipal principal,
        TakeReportRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (outcome, tester, report) = await LoadReportAsync(projectId, reportId, principal, ct);
        if (outcome != Outcome.Done) return outcome;

        outcome = report!.Take(tester!, request.Version);
        if (outcome != Outcome.Done) return outcome;

        return await SaveAsync(transaction, ct);
    }

    public async Task<Outcome> CompleteReportAsync(
        Guid projectId,
        Guid reportId,
        ClaimsPrincipal principal,
        CompleteReportRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (outcome, tester, report) = await LoadReportAsync(projectId, reportId, principal, ct);
        if (outcome != Outcome.Done) return outcome;

        outcome = report!.Complete(tester!, request.Explanation, request.Version);
        if (outcome != Outcome.Done) return outcome;

        return await SaveAsync(transaction, ct);
    }

    private async Task<(Outcome Outcome, Membership? Tester, Report? Report)> LoadReportAsync(
        Guid projectId,
        Guid reportId,
        ClaimsPrincipal principal,
        CancellationToken ct)
    {
        var (access, tester) = await projectActors.FindAsync(projectId, principal, false, ct, $"report:{reportId}");

        if (tester is null) return (access, null, null);
        if (!tester.HasRole(ProjectRole.Tester)) return (Outcome.Forbidden, null, null);

        var report = await db.Reports.SingleOrDefaultAsync(r => r.ProjectId == projectId && r.Id == reportId, ct);

        return report is null ? (Outcome.NotFound, null, null) : (Outcome.Done, tester, report);
    }

    private async Task<Outcome> SaveAsync(IDbContextTransaction transaction, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Outcome.Conflict;
        }

        await transaction.CommitAsync(ct);

        return Outcome.Done;
    }
}