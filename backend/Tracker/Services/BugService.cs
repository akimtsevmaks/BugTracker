using System.Data;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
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
                        (profile.IsAdmin || p.Members.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(p => p.Bugs
                .Where(b => states.Length == 0 || Enumerable.Contains(states, b.State))
                .Where(b => priorities.Length == 0 || Enumerable.Contains(priorities, b.Priority))
                .Where(b => request.AssigneeId == null || b.AssigneeId == request.AssigneeId)
                .Where(b => request.Mine != true || (b.Member != null && b.Member.UserId == profile.Id))
                .OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id)
                .Skip(offset).Take(limit)
                .Select(b => new BugSummaryResponse(
                    b.Id,
                    b.Title,
                    b.Priority,
                    b.State,
                    b.AssigneeId,
                    b.Member != null ? b.Member.User.DisplayName : null,
                    b.Deadline,
                    b.CreatedAt,
                    b.Version)).ToList())
            .SingleOrDefaultAsync(ct);
        
        return bugs is null
            ? new ListBugsResult(ListBugsStatus.ProjectNotFound)
            : new ListBugsResult(ListBugsStatus.Success, bugs);
    }
    
    public async Task<CreateBugResult> CreateBugAsync(
        Guid projectId,
        ClaimsPrincipal principal,
        CreateBugRequest request,
        CancellationToken ct = default)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null) return new CreateBugResult(BugActionStatus.Unauthorized);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var profile = await sessionService.GetProfileForWriteAsync(session, ct);

        if (profile is null) return new CreateBugResult(BugActionStatus.Unauthorized);
        if (profile.IsAdmin) return new CreateBugResult(BugActionStatus.Forbidden);

        await TransactionAdvisoryLocks.Shared(db, $"project:{projectId}", ct);

        var member = await db.Members
            .Where(m => m.ProjectId == projectId && m.UserId == profile.Id && m.IsActive && !m.Project.IsArchived)
            .Select(m => new { m.Id, m.Roles }).SingleOrDefaultAsync(ct);

        if (member is null) return new CreateBugResult(BugActionStatus.NotFound);
        if ((member.Roles & (int)ProjectRole.Tester) == 0) return new CreateBugResult(BugActionStatus.Forbidden);

        if (request.SourceReportId is { } reportId)
        {
            var status = await UpdateSourceReportAsync(projectId, reportId, member.Id, ct);
            if (status != BugActionStatus.Succeeded) return new CreateBugResult(status);
        }

        var bug = new Bug
        {
            ProjectId = projectId,
            AuthorId = member.Id,
            Attachments = request.Files.Select(AttachmentService.CreateAttachment).ToList(),
            SourceReportId = request.SourceReportId,
            Title = request.Title!.Trim(),
            Description = request.Description!.Trim(),
            ReproductionSteps = request.ReproductionSteps!.Trim(),
            Priority = Enum.Parse<BugPriority>(request.Priority!),
            State = BugState.Waiting,
            Version = 1,
            CreatedAt = DateTime.UtcNow
        };

        db.Bugs.Add(bug);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation,
                                               ConstraintName: "bugs_source_report_id_key"
                                           })
        {
            return new CreateBugResult(BugActionStatus.Conflict);
        }

        var card = new EditableBug(bug, member.Id, member.Roles);
        var operationId = Guid.NewGuid();

        db.Histories.Add(CreateHistory(card, operationId, bug.CreatedAt, HistoryProperty.State,
            null, bug.State.ToString()));

        var reason = request.PriorityReason?.Trim();
        if (!string.IsNullOrEmpty(reason))
            db.Histories.Add(CreateHistory(card, operationId, bug.CreatedAt, HistoryProperty.Priority,
                null, bug.Priority.ToString(), reason));

        await notificationService.AddForRoleAsync(bug, ProjectRole.Developer, "Новый баг", bug.CreatedAt, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new CreateBugResult(BugActionStatus.Succeeded, bug.Id);
    }

    private async Task<BugActionStatus> UpdateSourceReportAsync(
        Guid projectId,
        Guid reportId,
        Guid memberId,
        CancellationToken ct)
    {
        await TransactionAdvisoryLocks.Exclusive(db, $"report:{reportId}", ct);

        var reports = db.Reports.Where(r => r.ProjectId == projectId && r.Id == reportId);
        var updated = await reports
            .Where(r => r.State == ReportState.InProcessing && r.HandlerId == memberId && !r.Bugs.Any())
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Version, r => r.Version + 1), ct);

        if (updated != 0) return BugActionStatus.Succeeded;

        return await reports.AnyAsync(ct)
            ? BugActionStatus.Conflict
            : BugActionStatus.NotFound;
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
                        (profile.IsAdmin || b.Project.Members.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(b => new
            {
                Bug = b,
                AuthorName = b.MemberNavigation.User.DisplayName,
                AssigneeName = b.Member != null ? b.Member.User.DisplayName : null,
                Viewer = b.Project.Members.FirstOrDefault(m => !profile.IsAdmin && m.UserId == profile.Id && m.IsActive),
                Attachments = b.Attachments.OrderBy(a => a.Id)
                    .Select(a => new BugAttachmentResponse(a.Id, a.FileName)).ToList(),
                History = b.Histories.OrderBy(h => h.CreatedAt).ThenBy(h => h.Id)
                    .Select(h => new BugHistoryResponse(
                        h.Id, h.OperationId, h.Property, h.OldValue, h.NewValue,
                        h.Reason, h.CreatedAt, h.Member.User.DisplayName)).ToList(),
                Attempts = b.Attempts.OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
                    .Select(a => new BugAttemptResponse(
                        a.Id, a.Links, a.Result, a.Reason, a.CreatedAt, a.ReviewedAt,
                        a.MemberNavigation.User.DisplayName,
                        a.Member != null ? a.Member.User.DisplayName : null)).ToList(),
                Comments = b.Comments
                    .OrderByDescending(c => c.IsPinned).ThenBy(c => c.CreatedAt).ThenBy(c => c.Id)
                    .Select(c => new BugCommentResponse(
                        c.Id, c.Text, c.IsPinned, c.CreatedAt, c.Member.User.DisplayName,
                        c.Attachments.OrderBy(a => a.Id)
                            .Select(a => new BugAttachmentResponse(a.Id, a.FileName)).ToList())).ToList()
            })
            .SingleOrDefaultAsync(ct);

        
        await transaction.CommitAsync(ct);

        if (card is null) return null;

        
        var bug = card.Bug;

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
            GetAvailableActions(bug, card.Viewer),
            card.Attachments,
            card.History,
            card.Attempts,
            card.Comments);
    }

    private static List<string> GetAvailableActions(Bug bug, Member? viewer)
    {
        if (viewer is null || bug.State == BugState.Closed)
            return [];

        List<string> actions = ["comment", "pin"];
        var roles = (ProjectRole)viewer.Roles;

        if (GetAssignmentStatus(AssignmentAction.Take, bug.State, roles) == BugActionStatus.Succeeded)
            actions.Add("take");

        if (GetSubmitStatus(bug, viewer.Id, roles) == BugActionStatus.Succeeded)
            actions.Add("submit");

        if (GetAssignmentStatus(AssignmentAction.Assign, bug.State, roles) == BugActionStatus.Succeeded)
            actions.Add("assign");

        if (GetAssignmentStatus(AssignmentAction.Reassign, bug.State, roles) == BugActionStatus.Succeeded)
            actions.Add("reassign");

        if (GetPlanningStatus(bug.State, roles) == BugActionStatus.Succeeded)
        {
            actions.Add("priority");
            actions.Add("deadline");
        }

        // ReSharper disable once InvertIf
        if (GetReviewStatus(bug.State, roles) == BugActionStatus.Succeeded)
        {
            actions.Add("accept");
            actions.Add("reject");
        }

        return actions;
    }
    
    
    private enum AssignmentAction { Take, Assign, Reassign }

    
    public Task<BugActionStatus> TakeBugAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        TakeBugRequest request,
        CancellationToken ct = default) =>
        ChangeAssigneeAsync(projectId,
            bugId,
            principal,
            AssignmentAction.Take,
            null,
            request.Version,
            ct);

    public Task<BugActionStatus> AssignBugAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        AssignBugRequest request,
        CancellationToken ct = default) =>
        ChangeAssigneeAsync(projectId,
            bugId,
            principal,
            AssignmentAction.Assign,
            request.MemberId,
            request.Version,
            ct);

    public Task<BugActionStatus> ReassignBugAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        AssignBugRequest request,
        CancellationToken ct = default) =>
        ChangeAssigneeAsync(projectId,
            bugId,
            principal,
            AssignmentAction.Reassign,
            request.MemberId,
            request.Version,
            ct);

    
    
    private async Task<BugActionStatus> ChangeAssigneeAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        AssignmentAction action,
        Guid? memberId,
        int? version,
        CancellationToken ct)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null)
            return BugActionStatus.Unauthorized;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var (access, card) = await GetEditableBugAsync(projectId, bugId, session, ct);
        if (card is null) return access;

        
        var status = GetAssignmentStatus(action, card.Bug.State, (ProjectRole)card.Roles);
        if (status != BugActionStatus.Succeeded) return status;

        if (version.HasValue && version.Value != card.Bug.Version)
            return BugActionStatus.Conflict;

        var operationId = Guid.NewGuid();
        var createdAt = DateTime.UtcNow;
        var assigneeId = card.MemberId;

        if (action != AssignmentAction.Take)
        {
            var assignee = await db.Members
                .Where(m => m.ProjectId == projectId && m.Id == memberId && m.IsActive &&
                            (m.Roles & (int)ProjectRole.Developer) != 0)
                .Select(m => new { m.Id, m.UserId }).SingleOrDefaultAsync(ct);

            if (assignee is null) return BugActionStatus.InvalidAssignee;
            if (assignee.Id == card.Bug.AssigneeId) return BugActionStatus.Conflict;

            assigneeId = assignee.Id;
            var text = action == AssignmentAction.Assign ? "Вам назначен баг" : "Вам передан баг";
            await notificationService.AddForUserAsync(bugId, assignee.UserId, text, createdAt, ct);
        }

        db.Histories.Add(CreateHistory(card, operationId, createdAt,
            HistoryProperty.Assignee, card.Bug.AssigneeId?.ToString(), assigneeId.ToString()));
        card.Bug.AssigneeId = assigneeId;

        // ReSharper disable once InvertIf
        if (card.Bug.State == BugState.Waiting)
        {
            db.Histories.Add(CreateHistory(card, operationId, createdAt,
                HistoryProperty.State, nameof(BugState.Waiting), nameof(BugState.InWork)));
            card.Bug.State = BugState.InWork;
        }

        
        return await SaveBugAsync(card.Bug, transaction, ct);
    }
    
    private sealed record EditableBug(
        Bug Bug,
        Guid MemberId,
        int Roles);
    
    
    private async Task<(BugActionStatus Status, EditableBug? Card)> GetEditableBugAsync(
        Guid projectId,
        Guid bugId,
        SessionService.SessionIdentity session,
        CancellationToken ct)
    {
        var profile = await sessionService.GetProfileForWriteAsync(session, ct);
        if (profile is null) return (BugActionStatus.Unauthorized, null);
        if (profile.IsAdmin) return (BugActionStatus.Forbidden, null);

        await TransactionAdvisoryLocks.Shared(db, $"project:{projectId}", ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"bug:{bugId}", ct);

        var card = await db.Bugs
            .Where(b => b.ProjectId == projectId && b.Id == bugId && !b.Project.IsArchived)
            // ReSharper disable once EntityFramework.UnsupportedServerSideFunctionCall
            .SelectMany(b => b.Project.Members.Where(m => m.UserId == profile.Id && m.IsActive),
                (b, m) => new EditableBug(b, m.Id, m.Roles))
            .SingleOrDefaultAsync(ct);

        return card is null ? (BugActionStatus.NotFound, null) : (BugActionStatus.Succeeded, card);
    }
    
    private async Task<BugActionStatus> SaveBugAsync(
        Bug bug,
        IDbContextTransaction transaction,
        CancellationToken ct)
    {
        bug.Version++;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return BugActionStatus.Conflict;
        }

        await transaction.CommitAsync(ct);
        return BugActionStatus.Succeeded;
    }

    private static History CreateHistory(
        EditableBug card,
        Guid operationId,
        DateTime createdAt,
        HistoryProperty property,
        string? oldValue,
        string? newValue,
        string? reason = null) => new()
    {
        ProjectId = card.Bug.ProjectId,
        BugId = card.Bug.Id,
        ActorId = card.MemberId,
        OperationId = operationId,
        Property = property,
        OldValue = oldValue,
        NewValue = newValue,
        Reason = reason,
        CreatedAt = createdAt
    };
    
    
    
    public async Task<BugActionStatus> ChangePriorityAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        ChangeBugPriorityRequest request,
        CancellationToken ct = default)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null) return BugActionStatus.Unauthorized;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var (status, card) = await GetPlanningCardAsync(projectId, bugId, session, request.Version, ct);
        if (card is null) return status;

        var before = card.Bug.Priority;
        var after = Enum.Parse<BugPriority>(request.Priority!);
        if (before == after) return BugActionStatus.Conflict;

        card.Bug.Priority = after;
        db.Histories.Add(CreateHistory(card, Guid.NewGuid(), DateTime.UtcNow, HistoryProperty.Priority,
            before.ToString(), after.ToString(), request.Reason!.Trim()));

        return await SaveBugAsync(card.Bug, transaction, ct);
    }

    public async Task<BugActionStatus> ChangeDeadlineAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        ChangeBugDeadlineRequest request,
        CancellationToken ct = default)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null) return BugActionStatus.Unauthorized;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var (status, card) = await GetPlanningCardAsync(projectId, bugId, session, request.Version, ct);
        if (card is null) return status;

        var before = card.Bug.Deadline;
        var after = request.Deadline;
        if (before == after) return BugActionStatus.Conflict;

        card.Bug.Deadline = after;
        db.Histories.Add(CreateHistory(card, Guid.NewGuid(), DateTime.UtcNow, HistoryProperty.Deadline,
            before?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            after?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            request.Reason!.Trim()));

        return await SaveBugAsync(card.Bug, transaction, ct);
    }

    private async Task<(BugActionStatus Status, EditableBug? Card)> GetPlanningCardAsync(
        Guid projectId,
        Guid bugId,
        SessionService.SessionIdentity session,
        int? version,
        CancellationToken ct)
    {
        var (access, card) = await GetEditableBugAsync(projectId, bugId, session, ct);
        if (card is null) return (access, null);

        var status = GetPlanningStatus(card.Bug.State, (ProjectRole)card.Roles);
        if (status != BugActionStatus.Succeeded) return (status, null);

        if (version.HasValue && version.Value != card.Bug.Version)
            return (BugActionStatus.Conflict, null);

        return (BugActionStatus.Succeeded, card);
    }
    
    public async Task<BugActionStatus> SubmitFixAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        SubmitBugFixRequest request,
        CancellationToken ct = default)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null) return BugActionStatus.Unauthorized;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var (access, card) = await GetEditableBugAsync(projectId, bugId, session, ct);
        if (card is null) return access;

        var bug = card.Bug;
        var status = GetSubmitStatus(bug, card.MemberId, (ProjectRole)card.Roles);
        if (status != BugActionStatus.Succeeded) return status;

        if (request.Version is { } version && version != bug.Version
            || await db.Attempts.AnyAsync(a => a.BugId == bugId && a.Result == null, ct))
            return BugActionStatus.Conflict;

        var now = DateTime.UtcNow;
        db.Attempts.Add(new Attempt
        {
            ProjectId = projectId,
            BugId = bugId,
            SubmittedById = card.MemberId,
            Links = request.Links!.Select(link => link.Trim()).Distinct(StringComparer.Ordinal).ToArray(),
            CreatedAt = now
        });

        db.Histories.Add(CreateHistory(card, Guid.NewGuid(), now, HistoryProperty.State,
            bug.State.ToString(), nameof(BugState.OnReview)));
        bug.State = BugState.OnReview;

        await notificationService.AddForRoleAsync(bug, ProjectRole.Tester, "Исправление на проверке", now, ct);
        return await SaveBugAsync(bug, transaction, ct);
    }
    
    public Task<BugActionStatus> AcceptFixAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        AcceptBugFixRequest request,
        CancellationToken ct = default) =>
        ReviewFixAsync(projectId, bugId, principal, AttemptResult.Accepted, request.ReleaseUrl!, request.Version, ct);

    public Task<BugActionStatus> RejectFixAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        RejectBugFixRequest request,
        CancellationToken ct = default) =>
        ReviewFixAsync(projectId, bugId, principal, AttemptResult.Returned, request.Reason!, request.Version, ct);

    
    private async Task<BugActionStatus> ReviewFixAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        AttemptResult result,
        string reviewValue,
        int? version,
        CancellationToken ct)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null) return BugActionStatus.Unauthorized;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var (access, card) = await GetEditableBugAsync(projectId, bugId, session, ct);
        if (card is null) return access;

        var bug = card.Bug;
        var status = GetReviewStatus(bug.State, (ProjectRole)card.Roles);
        if (status != BugActionStatus.Succeeded) return status;

        if (version.HasValue && version.Value != bug.Version)
            return BugActionStatus.Conflict;

        var attempt = await db.Attempts.SingleOrDefaultAsync(a => a.BugId == bugId && a.Result == null, ct);
        if (attempt is null) return BugActionStatus.Conflict;

        var now = DateTime.UtcNow;
        var operationId = Guid.NewGuid();
        var value = reviewValue.Trim();

        attempt.ReviewerId = card.MemberId;
        attempt.ReviewedAt = now;
        attempt.Result = result;

        var before = bug.State;
        if (result == AttemptResult.Accepted)
        {
            db.Histories.Add(CreateHistory(card, operationId, now, HistoryProperty.ReleaseUrl,
                bug.ReleaseUrl, value));

            bug.ReleaseUrl = value;
            bug.State = BugState.Closed;
        }
        else
        {
            attempt.Reason = value;
            bug.State = BugState.InWork;

            var assigneeUserId = await db.Members
                .Where(m => m.ProjectId == projectId && m.Id == bug.AssigneeId)
                .Select(m => m.UserId).SingleAsync(ct);

            await notificationService.AddForUserAsync(bugId, assigneeUserId, "Исправление возвращено", now, ct);
        }

        db.Histories.Add(CreateHistory(card, operationId, now, HistoryProperty.State,
            before.ToString(), bug.State.ToString(), attempt.Reason));

        return await SaveBugAsync(bug, transaction, ct);
    }
    
    
    public async Task<CreateCommentResult> CreateCommentAsync(
        Guid projectId,
        Guid bugId,
        ClaimsPrincipal principal,
        CreateCommentRequest request,
        CancellationToken ct = default)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null) return new CreateCommentResult(BugActionStatus.Unauthorized);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var (access, card) = await GetEditableBugAsync(projectId, bugId, session, ct);

        if (card is null) return new CreateCommentResult(access);
        if (card.Bug.State == BugState.Closed) return new CreateCommentResult(BugActionStatus.Conflict);

        var comment = new Comment
        {
            ProjectId = projectId,
            BugId = bugId,
            AuthorId = card.MemberId,
            Attachments = request.Files.Select(AttachmentService.CreateAttachment).ToList(),
            Text = request.Text!.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        db.Comments.Add(comment);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new CreateCommentResult(BugActionStatus.Succeeded, comment.Id);
    }
    
    
    public async Task<BugActionStatus> SetCommentPinnedAsync(
        Guid projectId,
        Guid bugId,
        Guid commentId,
        ClaimsPrincipal principal,
        PinCommentRequest request,
        CancellationToken ct = default)
    {
        var session = SessionService.ReadSession(principal);
        if (session is null) return BugActionStatus.Unauthorized;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var (access, card) = await GetEditableBugAsync(projectId, bugId, session, ct);
        if (card is null) return access;
        if (card.Bug.State == BugState.Closed) return BugActionStatus.Conflict;

        var pinned = request.Pinned!.Value;
        var updated = await db.Comments
            .Where(c => c.Id == commentId && c.BugId == bugId && c.ProjectId == projectId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsPinned, pinned), ct);

        if (updated == 0) return BugActionStatus.NotFound;

        await transaction.CommitAsync(ct);
        return BugActionStatus.Succeeded;
    }

    private static BugActionStatus GetReviewStatus(BugState state, ProjectRole roles)
    {
        if (!roles.HasFlag(ProjectRole.Tester)) return BugActionStatus.Forbidden;
        return state == BugState.OnReview ? BugActionStatus.Succeeded : BugActionStatus.Conflict;
    }

    private static BugActionStatus GetSubmitStatus(Bug bug, Guid memberId, ProjectRole roles)
    {
        if (!roles.HasFlag(ProjectRole.Developer) || bug.AssigneeId != memberId)
            return BugActionStatus.Forbidden;

        return bug.State == BugState.InWork ? BugActionStatus.Succeeded : BugActionStatus.Conflict;
    }

    private static BugActionStatus GetPlanningStatus(BugState state, ProjectRole roles)
    {
        if (!roles.HasFlag(ProjectRole.TeamLead)) return BugActionStatus.Forbidden;
        return state == BugState.Closed ? BugActionStatus.Conflict : BugActionStatus.Succeeded;
    }

    private static BugActionStatus GetAssignmentStatus(AssignmentAction action, BugState state, ProjectRole roles)
    {
        var requiredRole = action == AssignmentAction.Take ? ProjectRole.Developer : ProjectRole.TeamLead;
        if (!roles.HasFlag(requiredRole)) return BugActionStatus.Forbidden;

        var requiredState = action == AssignmentAction.Reassign ? BugState.InWork : BugState.Waiting;
        return state == requiredState ? BugActionStatus.Succeeded : BugActionStatus.Conflict;
    }
}