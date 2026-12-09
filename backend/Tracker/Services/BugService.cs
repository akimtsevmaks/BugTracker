using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.DTOs;
using Tracker.Infrastructure;
using Tracker.Services.Accounts;

namespace Tracker.Services;

public sealed class BugService(TrackerDbContext db, SessionService sessionService, NotificationService notificationService)
{
    public async Task<ListBugsResult> GetBugsAsync(
        Guid projectId,
        AccountProfile profile,
        ListBugsRequest request,
        CancellationToken ct = default)
    {
        if (profile.IsAdmin && request.Mine == true)
            return new ListBugsResult(ListBugsStatus.Forbidden);
        
        var states = request.States ?? [];
        var priorities = request.Priorities ?? [];
        var offset = request.Offset ?? 0;
        var limit = request.Limit ?? 100;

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
                .Skip(offset).Take(limit)
                .Select(b => new BugSummaryResponse(
                    b.Id,
                    b.Title,
                    b.Priority,
                    b.State,
                    b.AssigneeId,
                    b.Assignee != null ? b.Assignee.User.DisplayName : null,
                    b.Deadline,
                    b.CreatedAt,
                    b.Version)).ToList())
            .SingleOrDefaultAsync(ct);
        
        return bugs is null
            ? new ListBugsResult(ListBugsStatus.ProjectNotFound)
            : new ListBugsResult(ListBugsStatus.Success, bugs);
    }

    public async Task<CreateBugResult> CreateBugAsync(
        Guid projectId, ClaimsPrincipal principal, CreateBugRequest request, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var (access, actor) = await GetActorAsync(projectId, principal, ct);
        if (actor is null) return new CreateBugResult(access);
        if (!actor.HasRole(ProjectRole.Tester)) return new CreateBugResult(BugActionStatus.Forbidden);

        Report? source = null;
        if (request.SourceReportId is { } reportId)
        {
            await TransactionAdvisoryLocks.Exclusive(db, $"report:{reportId}", ct);
            source = await db.Reports.Include(r => r.CreatedBug)
                .SingleOrDefaultAsync(r => r.ProjectId == projectId && r.Id == reportId, ct);
            if (source is null) return new CreateBugResult(BugActionStatus.NotFound);
        }

        var status = actor.Project.CreateBug(actor, request.Title!, request.Description!, request.ReproductionSteps!,
            Enum.Parse<BugPriority>(request.Priority!), source, request.Files.Select(AttachmentService.CreateAttachment),
            request.PriorityReason, out var bug);
        if (bug is null) return new CreateBugResult(status);

        db.Bugs.Add(bug);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new CreateBugResult(BugActionStatus.Conflict);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "bugs_source_report_id_key" })
        {
            return new CreateBugResult(BugActionStatus.Conflict);
        }

        await notificationService.AddForRoleAsync(bug, ProjectRole.Developer, "Новый баг", bug.CreatedAt, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new CreateBugResult(BugActionStatus.Succeeded, bug.Id);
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
                Viewer = b.Project.Memberships.FirstOrDefault(m => !profile.IsAdmin && m.UserId == profile.Id && m.IsActive),
                Attachments = b.Attachments.OrderBy(a => a.Id)
                    .Select(a => new BugAttachmentResponse(a.Id, a.FileName)).ToList(),
                History = b.Histories.OrderBy(h => h.CreatedAt).ThenBy(h => h.Id)
                    .Select(h => new BugHistoryResponse(
                        h.Id, h.OperationId, h.Property, h.OldValue, h.NewValue,
                        h.Reason, h.CreatedAt, h.Actor.User.DisplayName)).ToList(),
                Attempts = b.Attempts.OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
                    .Select(a => new BugAttemptResponse(
                        a.Id, a.Links, a.Review == null ? null : a.Review.Result,
                        a.Review == null ? null : a.Review.Reason, a.CreatedAt,
                        a.Review == null ? null : a.Review.ReviewedAt,
                        a.SubmittedBy.User.DisplayName,
                        a.Reviewer == null ? null : a.Reviewer.User.DisplayName)).ToList(),
                Comments = b.Comments
                    .OrderByDescending(c => c.IsPinned).ThenBy(c => c.CreatedAt).ThenBy(c => c.Id)
                    .Select(c => new BugCommentResponse(
                        c.Id, c.Text, c.IsPinned, c.CreatedAt, c.Author.User.DisplayName,
                        c.Attachments.OrderBy(a => a.Id)
                            .Select(a => new BugAttachmentResponse(a.Id, a.FileName)).ToList())).ToList()
            })
            .SingleOrDefaultAsync(ct);

        
        await transaction.CommitAsync(ct);

        if (card is null) return null;

        
        var bug = card.Bug;
        var hasPendingAttempt = card.Attempts.Any(a => a.Result is null);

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
            Enum.GetValues<BugAction>()
                .Where(action => bug.CheckAction(action, card.Viewer, hasPendingAttempt) == BugActionStatus.Succeeded)
                .Select(action => action.ToString().ToLowerInvariant()).ToList(),
            card.Attachments,
            card.History,
            card.Attempts,
            card.Comments);
    }

    public Task<BugActionStatus> TakeBugAsync(Guid projectId, Guid bugId, ClaimsPrincipal principal,
        TakeBugRequest request, CancellationToken ct = default) =>
        EditBugAsync(projectId, bugId, principal, request.Version, BugAction.Take,
            (bug, actor) => Task.FromResult(bug.Take(actor)), ct);

    public Task<BugActionStatus> AssignBugAsync(Guid projectId, Guid bugId, ClaimsPrincipal principal,
        AssignBugRequest request, CancellationToken ct = default) =>
        AssignAsync(projectId, bugId, principal, request, BugAction.Assign, ct);

    public Task<BugActionStatus> ReassignBugAsync(Guid projectId, Guid bugId, ClaimsPrincipal principal,
        AssignBugRequest request, CancellationToken ct = default) =>
        AssignAsync(projectId, bugId, principal, request, BugAction.Reassign, ct);

    private Task<BugActionStatus> AssignAsync(Guid projectId, Guid bugId, ClaimsPrincipal principal,
        AssignBugRequest request, BugAction action, CancellationToken ct) =>
        EditBugAsync(projectId, bugId, principal, request.Version, action, async (bug, actor) =>
        {
            var developer = await db.Memberships.SingleOrDefaultAsync(m => m.ProjectId == projectId && m.Id == request.MemberId, ct);
            var assign = action == BugAction.Assign;
            var status = assign ? bug.Assign(actor, developer) : bug.Reassign(actor, developer);
            if (status == BugActionStatus.Succeeded)
                await notificationService.AddForUserAsync(bug.Id, developer!.UserId,
                    assign ? "Вам назначен баг" : "Вам передан баг", DateTime.UtcNow, ct);
            return status;
        }, ct);

    public Task<BugActionStatus> ChangePriorityAsync(Guid projectId, Guid bugId, ClaimsPrincipal principal,
        ChangeBugPriorityRequest request, CancellationToken ct = default) =>
        EditBugAsync(projectId, bugId, principal, request.Version, BugAction.Priority,
            (bug, actor) => Task.FromResult(bug.ChangePriority(actor, Enum.Parse<BugPriority>(request.Priority!), request.Reason)), ct);

    public Task<BugActionStatus> ChangeDeadlineAsync(Guid projectId, Guid bugId, ClaimsPrincipal principal,
        ChangeBugDeadlineRequest request, CancellationToken ct = default) =>
        EditBugAsync(projectId, bugId, principal, request.Version, BugAction.Deadline,
            (bug, actor) => Task.FromResult(bug.SetDeadline(actor, request.Deadline, request.Reason)), ct);

    public Task<BugActionStatus> SubmitFixAsync(Guid projectId, Guid bugId, ClaimsPrincipal principal,
        SubmitBugFixRequest request, CancellationToken ct = default) =>
        EditBugAsync(projectId, bugId, principal, request.Version, BugAction.Submit, async (bug, actor) =>
        {
            var status = bug.SubmitFix(actor, request.Links!, out var attempt);
            if (attempt is not null)
                await notificationService.AddForRoleAsync(bug, ProjectRole.Tester, "Исправление на проверке", attempt.CreatedAt, ct);
            return status;
        }, ct);

    public Task<BugActionStatus> AcceptFixAsync(Guid projectId, Guid bugId, ClaimsPrincipal principal,
        AcceptBugFixRequest request, CancellationToken ct = default) =>
        EditBugAsync(projectId, bugId, principal, request.Version, BugAction.Accept,
            (bug, actor) => Task.FromResult(bug.AcceptFix(actor, request.ReleaseUrl)), ct);

    public Task<BugActionStatus> RejectFixAsync(Guid projectId, Guid bugId, ClaimsPrincipal principal,
        RejectBugFixRequest request, CancellationToken ct = default) =>
        EditBugAsync(projectId, bugId, principal, request.Version, BugAction.Reject, async (bug, actor) =>
        {
            var status = bug.RejectFix(actor, request.Reason);
            if (status == BugActionStatus.Succeeded)
                await notificationService.AddForUserAsync(bug.Id, bug.Assignee!.UserId, "Исправление возвращено", DateTime.UtcNow, ct);
            return status;
        }, ct);

    public async Task<CreateCommentResult> CreateCommentAsync(Guid projectId, Guid bugId, ClaimsPrincipal principal,
        CreateCommentRequest request, CancellationToken ct = default)
    {
        Comment? comment = null;
        var status = await EditBugAsync(projectId, bugId, principal, null, BugAction.Comment,
            (bug, actor) => Task.FromResult(bug.AddComment(actor, request.Text,
                request.Files.Select(AttachmentService.CreateAttachment), out comment)), ct);
        return new CreateCommentResult(status, status == BugActionStatus.Succeeded ? comment!.Id : null);
    }

    public Task<BugActionStatus> SetCommentPinnedAsync(Guid projectId, Guid bugId, Guid commentId,
        ClaimsPrincipal principal, PinCommentRequest request, CancellationToken ct = default) =>
        EditBugAsync(projectId, bugId, principal, null, BugAction.Pin, async (_, actor) =>
        {
            var comment = await db.Comments.SingleOrDefaultAsync(c => c.ProjectId == projectId
                && c.BugId == bugId && c.Id == commentId, ct);
            if (comment is null) return BugActionStatus.NotFound;
            return request.Pinned == true ? comment.Pin(actor) : comment.Unpin(actor);
        }, ct);

    private async Task<(BugActionStatus Access, Membership? Actor)> GetActorAsync(
        Guid projectId, ClaimsPrincipal principal, CancellationToken ct)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null) return (BugActionStatus.Unauthorized, null);
        var profile = await sessionService.GetProfileForWriteAsync(session, ct);
        if (profile is null) return (BugActionStatus.Unauthorized, null);
        if (profile.IsAdmin) return (BugActionStatus.Forbidden, null);

        await TransactionAdvisoryLocks.Shared(db, $"project:{projectId}", ct);
        var actor = await db.Memberships.Include(m => m.Project)
            .SingleOrDefaultAsync(m => m.ProjectId == projectId && m.UserId == profile.Id && m.IsActive && !m.Project.IsArchived, ct);
        return actor is null ? (BugActionStatus.NotFound, null) : (BugActionStatus.Succeeded, actor);
    }

    private async Task<BugActionStatus> EditBugAsync(Guid projectId, Guid bugId, ClaimsPrincipal principal,
        int? version, BugAction action, Func<Bug, Membership, Task<BugActionStatus>> edit, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var (access, actor) = await GetActorAsync(projectId, principal, ct);
        if (actor is null) return access;

        await TransactionAdvisoryLocks.Exclusive(db, $"bug:{bugId}", ct);
        var query = db.Bugs.Where(b => b.ProjectId == projectId && b.Id == bugId);
        if (action is BugAction.Submit or BugAction.Accept or BugAction.Reject)
            query = query.Include(b => b.Attempts.Where(a => a.Review == null));
        if (action == BugAction.Reject)
            query = query.Include(b => b.Assignee);
        var bug = await query.SingleOrDefaultAsync(ct);
        if (bug is null) return BugActionStatus.NotFound;

        var allowed = bug.CheckAction(action, actor);
        if (allowed != BugActionStatus.Succeeded) return allowed;
        if (version.HasValue && version != bug.Version) return BugActionStatus.Conflict;
        var status = await edit(bug, actor);
        if (status != BugActionStatus.Succeeded) return status;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return BugActionStatus.Conflict;
        }
        await transaction.CommitAsync(ct);
        return status;
    }
}