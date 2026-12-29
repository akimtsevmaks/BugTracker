using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.DTOs;
using Tracker.Infrastructure;

namespace Tracker.Services;

public sealed class BugService(
    TrackerDbContext db,
    ProjectActors projectActors,
    NotificationService notificationService)
{
    public async Task<QueryResult<List<BugSummaryResponse>>> GetBugsAsync(
        Guid projectId,
        AccountProfile profile,
        ListBugsRequest request,
        CancellationToken ct = default)
    {
        if (profile.IsAdmin && request.Mine == true) return new QueryResult<List<BugSummaryResponse>>(Outcome.Forbidden);

        var states = request.States ?? [];
        var priorities = request.Priorities ?? [];

        var bugs = await db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId && !p.IsArchived &&
                        (profile.IsAdmin || p.Memberships.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(p => p.Bugs
                .Where(b => states.Length == 0 || Enumerable.Contains(states, b.State))
                .Where(b => priorities.Length == 0 || Enumerable.Contains(priorities, b.Priority))
                .Where(b => request.AssigneeId == null || b.AssigneeId == request.AssigneeId)
                .Where(b => request.Mine != true || (b.Assignee != null && b.Assignee.UserId == profile.Id))
                .OrderByDescending(b => request.FirstState.HasValue && b.State == request.FirstState)
                .ThenByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id)
                .Skip(request.Offset ?? 0).Take(request.Limit ?? 100)
                .Select(b => new BugSummaryResponse(
                    b.Id,
                    b.Title,
                    b.Priority,
                    b.State,
                    b.AssigneeId,
                    b.Assignee != null ? b.Assignee.User.DisplayName : null,
                    b.Deadline,
                    b.CreatedAt,
                    b.Version)).ToList()).SingleOrDefaultAsync(ct);

        return bugs is null
            ? new QueryResult<List<BugSummaryResponse>>(Outcome.NotFound)
            : new QueryResult<List<BugSummaryResponse>>(Outcome.Done, bugs);
    }

    public async Task<BugDetailsResponse?> GetBugDetailsAsync(
        Guid projectId,
        Guid bugId,
        AccountProfile profile,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);

        var card = await db.Bugs.AsNoTracking().AsSplitQuery()
            .Where(b => b.ProjectId == projectId && b.Id == bugId && !b.Project.IsArchived &&
                        (profile.IsAdmin || b.Project.Memberships.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(b => new
            {
                Bug = b,
                AuthorName = b.Author.User.DisplayName,
                AssigneeName = b.Assignee != null ? b.Assignee.User.DisplayName : null,
                Member = b.Project.Memberships.FirstOrDefault(m => !profile.IsAdmin && m.UserId == profile.Id && m.IsActive),
                Attachments = b.Attachments
                    .OrderBy(a => a.Id)
                    .Select(a => new BugAttachmentResponse(a.Id, a.FileName)).ToList(),
                History = b.Histories
                    .OrderBy(h => h.CreatedAt).ThenBy(h => h.Id)
                    .Select(h => new BugHistoryResponse(
                        h.Id,
                        h.OperationId,
                        h.Property,
                        h.OldValue,
                        h.NewValue,
                        h.Reason,
                        h.CreatedAt,
                        h.Actor.User.DisplayName,
                        h.Property == HistoryProperty.Assignee
                            ? b.Project.Memberships.Where(m => m.Id.ToString() == h.NewValue)
                                .Select(m => m.User.DisplayName).FirstOrDefault()
                            : null)).ToList(),
                Attempts = b.Attempts
                    .OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
                    .Select(a => new BugAttemptResponse(
                        a.Id,
                        a.Links,
                        a.Review == null ? null : a.Review.Result,
                        a.Review == null ? null : a.Review.Reason,
                        a.CreatedAt,
                        a.Review == null ? null : a.Review.ReviewedAt,
                        a.SubmittedBy.User.DisplayName,
                        a.Reviewer == null ? null : a.Reviewer.User.DisplayName)).ToList(),
                Comments = b.Comments
                    .OrderByDescending(c => c.IsPinned).ThenBy(c => c.CreatedAt).ThenBy(c => c.Id)
                    .Select(c => new BugCommentResponse(
                        c.Id,
                        c.Text,
                        c.IsPinned,
                        c.CreatedAt,
                        c.Author.User.DisplayName,
                        c.Attachments
                            .OrderBy(a => a.Id)
                            .Select(a => new BugAttachmentResponse(a.Id, a.FileName)).ToList())).ToList()
            }).SingleOrDefaultAsync(ct);

        await transaction.CommitAsync(ct);

        if (card is null) return null;

        var bug = card.Bug;
        var hasPendingAttempt = card.Attempts.Any(a => a.Result is null);

        var actions = Enum.GetValues<BugAction>()
            .Where(action => CheckPermission(action, bug, card.Member) == Outcome.Done &&
                             bug.CanDo(action, hasPendingAttempt))
            .Select(action => action.ToString().ToLowerInvariant()).ToList();

        return new BugDetailsResponse(
            bug.Id,
            bug.Title,
            bug.Description,
            bug.ReproductionSteps,
            bug.Priority,
            bug.State,
            bug.Deadline,
            bug.AuthorId,
            card.AuthorName,
            bug.AssigneeId,
            card.AssigneeName,
            bug.SourceReportId,
            bug.ReleaseUrl,
            bug.CreatedAt,
            bug.Version,
            actions,
            card.Attachments,
            card.History,
            card.Attempts,
            card.Comments);
    }

    public async Task<CommandResult> CreateBugAsync(
        Guid projectId,
        ClaimsPrincipal principal,
        CreateBugRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (access, author) = await projectActors.FindAsync(projectId, principal, true, ct);

        if (author is null) return new CommandResult(access);
        if (!author.HasRole(ProjectRole.Tester)) return new CommandResult(Outcome.Forbidden);

        Report? sourceReport = null;

        if (request.SourceReportId is { } reportId)
        {
            await TransactionAdvisoryLocks.Exclusive(db, $"report:{reportId}", ct);

            sourceReport = await db.Reports
                .Include(r => r.CreatedBug)
                .SingleOrDefaultAsync(r => r.ProjectId == projectId && r.Id == reportId, ct);

            if (sourceReport is null) return new CommandResult(Outcome.NotFound);
        }

        var outcome = author.Project.CreateBug(
            author,
            request.Title!,
            request.Description!,
            request.ReproductionSteps!,
            Enum.Parse<BugPriority>(request.Priority!),
            sourceReport,
            AttachmentService.CreateAttachments(request.Files),
            request.PriorityReason,
            out var bug);

        if (bug is null) return new CommandResult(outcome);

        db.Bugs.Add(bug);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new CommandResult(Outcome.Conflict);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation,
                                               ConstraintName: "bugs_source_report_id_key"
                                           })
        {
            return new CommandResult(Outcome.Conflict);
        }

        await notificationService.AddForRoleAsync(bug, ProjectRole.Developer, "Новый баг", bug.CreatedAt, ct);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new CommandResult(Outcome.Done, bug.Id);
    }

    public async Task<Outcome> TakeBugAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        TakeBugRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (outcome, member, bug) = await LoadBugAsync(projectId, bugId, principal, request.Version, BugAction.Take, ct);
        if (outcome != Outcome.Done) return outcome;

        outcome = bug!.Take(member!);
        if (outcome != Outcome.Done) return outcome;

        return await SaveAsync(transaction, ct);
    }

    public async Task<Outcome> AssignBugAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        AssignBugRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (outcome, member, bug) = await LoadBugAsync(projectId, bugId, principal, request.Version, BugAction.Assign, ct);
        if (outcome != Outcome.Done) return outcome;

        var developer = await db.Memberships
            .SingleOrDefaultAsync(m => m.ProjectId == projectId && m.Id == request.MemberId, ct);

        outcome = bug!.Assign(member!, developer);
        if (outcome != Outcome.Done) return outcome;

        await notificationService.AddForUserAsync(bug.Id, developer!.UserId, "Вам назначен баг", DateTime.UtcNow, ct);

        return await SaveAsync(transaction, ct);
    }

    public async Task<Outcome> ReassignBugAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        AssignBugRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (outcome, member, bug) = await LoadBugAsync(projectId, bugId, principal, request.Version, BugAction.Reassign, ct);
        if (outcome != Outcome.Done) return outcome;

        var developer = await db.Memberships
            .SingleOrDefaultAsync(m => m.ProjectId == projectId && m.Id == request.MemberId, ct);

        outcome = bug!.Reassign(member!, developer);
        if (outcome != Outcome.Done) return outcome;

        await notificationService.AddForUserAsync(bug.Id, developer!.UserId, "Вам передан баг", DateTime.UtcNow, ct);

        return await SaveAsync(transaction, ct);
    }

    public async Task<Outcome> ChangePriorityAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        ChangeBugPriorityRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (outcome, member, bug) = await LoadBugAsync(projectId, bugId, principal, request.Version, BugAction.Priority, ct);
        if (outcome != Outcome.Done) return outcome;

        outcome = bug!.ChangePriority(member!, Enum.Parse<BugPriority>(request.Priority!), request.Reason);
        if (outcome != Outcome.Done) return outcome;

        await notificationService.AddForRoleAsync(bug, ProjectRole.Developer, "Изменен приоритет бага",
            DateTime.UtcNow, ct, memberId: bug.AssigneeId);
        return await SaveAsync(transaction, ct);
    }

    public async Task<Outcome> ChangeDeadlineAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        ChangeBugDeadlineRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (outcome, member, bug) = await LoadBugAsync(projectId, bugId, principal, request.Version, BugAction.Deadline, ct);
        if (outcome != Outcome.Done) return outcome;

        outcome = bug!.ChangeDeadline(member!, request.Deadline, request.Reason);
        if (outcome != Outcome.Done) return outcome;

        await notificationService.AddForRoleAsync(bug, ProjectRole.Developer, "Изменен дедлайн бага",
            DateTime.UtcNow, ct, memberId: bug.AssigneeId);
        return await SaveAsync(transaction, ct);
    }

    public async Task<Outcome> SubmitFixAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        SubmitBugFixRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (outcome, member, bug) = await LoadBugAsync(projectId, bugId, principal, request.Version, BugAction.Submit, ct);
        if (outcome != Outcome.Done) return outcome;

        outcome = bug!.SubmitFix(member!, request.Links!, out var attempt);
        if (outcome != Outcome.Done) return outcome;

        await notificationService.AddForRoleAsync(bug, ProjectRole.Tester, "Исправление на проверке", attempt!.CreatedAt, ct);

        return await SaveAsync(transaction, ct);
    }

    public async Task<Outcome> AcceptFixAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        AcceptBugFixRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (outcome, member, bug) = await LoadBugAsync(projectId, bugId, principal, request.Version, BugAction.Accept, ct);
        if (outcome != Outcome.Done) return outcome;

        outcome = bug!.AcceptFix(member!, request.ReleaseUrl);
        if (outcome != Outcome.Done) return outcome;

        return await SaveAsync(transaction, ct);
    }

    public async Task<Outcome> RejectFixAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        RejectBugFixRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (outcome, member, bug) = await LoadBugAsync(projectId, bugId, principal, request.Version, BugAction.Reject, ct);
        if (outcome != Outcome.Done) return outcome;

        outcome = bug!.RejectFix(member!, request.Reason);
        if (outcome != Outcome.Done) return outcome;

        await notificationService.AddForUserAsync(bug.Id, bug.Assignee!.UserId, "Исправление возвращено", DateTime.UtcNow, ct);

        return await SaveAsync(transaction, ct);
    }

    public async Task<CommandResult> CreateCommentAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        CreateCommentRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (outcome, member, bug) = await LoadBugAsync(projectId, bugId, principal, null, BugAction.Comment, ct);
        if (outcome != Outcome.Done) return new CommandResult(outcome);

        outcome = bug!.AddComment(member!, request.Text!, AttachmentService.CreateAttachments(request.Files), out var comment);
        if (outcome != Outcome.Done) return new CommandResult(outcome);

        outcome = await SaveAsync(transaction, ct);

        return outcome == Outcome.Done ? new CommandResult(Outcome.Done, comment!.Id) : new CommandResult(outcome);
    }

    public async Task<Outcome> SetCommentPinnedAsync(
        Guid projectId,
        Guid bugId,
        Guid commentId,
        ClaimsPrincipal principal,
        PinCommentRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var (outcome, _, _) = await LoadBugAsync(projectId, bugId, principal, null, BugAction.Pin, ct);
        if (outcome != Outcome.Done) return outcome;

        var comment = await db.Comments
            .SingleOrDefaultAsync(c => c.ProjectId == projectId && c.BugId == bugId && c.Id == commentId, ct);

        if (comment is null) return Outcome.NotFound;

        comment.SetPinned(request.Pinned == true);

        return await SaveAsync(transaction, ct);
    }

    private async Task<(Outcome Outcome, Membership? Member, Bug? Bug)> LoadBugAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        int? version,
        BugAction action,
        CancellationToken ct)
    {
        var (access, member) = await projectActors.FindAsync(projectId, principal, true, ct);
        if (member is null) return (access, null, null);

        await TransactionAdvisoryLocks.Exclusive(db, $"bug:{bugId}", ct);

        var query = db.Bugs.Where(b => b.ProjectId == projectId && b.Id == bugId);

        if (action is BugAction.Submit or BugAction.Accept or BugAction.Reject)
            query = query.Include(b => b.Attempts.Where(a => a.Review == null));

        if (action == BugAction.Reject)
            query = query.Include(b => b.Assignee);

        var bug = await query.SingleOrDefaultAsync(ct);
        if (bug is null) return (Outcome.NotFound, null, null);

        var permission = CheckPermission(action, bug, member);

        if (permission != Outcome.Done) return (permission, null, null);
        if (!bug.CanDo(action) || version.HasValue && version != bug.Version) return (Outcome.Conflict, null, null);

        return (Outcome.Done, member, bug);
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

    private static Outcome CheckPermission(BugAction action, Bug bug, Membership? member)
    {
        if (member is null || !member.IsActive || member.ProjectId != bug.ProjectId) return Outcome.Forbidden;

        var role = action switch
        {
            BugAction.Take or BugAction.Submit => ProjectRole.Developer,
            BugAction.Assign or BugAction.Reassign or BugAction.Priority or BugAction.Deadline => ProjectRole.TeamLead,
            BugAction.Accept or BugAction.Reject => ProjectRole.Tester,
            _ => ProjectRole.None
        };

        if (role != ProjectRole.None && !member.HasRole(role) ||
            action == BugAction.Submit && bug.AssigneeId != member.Id) return Outcome.Forbidden;

        return Outcome.Done;
    }
}