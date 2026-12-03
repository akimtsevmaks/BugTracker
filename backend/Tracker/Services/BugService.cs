using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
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

        if (roles.HasFlag(ProjectRole.Developer) && bug.State == BugState.InWork && bug.AssigneeId == viewer.Id)
            actions.Add("submit");

        if (GetAssignmentStatus(AssignmentAction.Assign, bug.State, roles) == BugActionStatus.Succeeded)
            actions.Add("assign");

        if (GetAssignmentStatus(AssignmentAction.Reassign, bug.State, roles) == BugActionStatus.Succeeded)
            actions.Add("reassign");

        if (roles.HasFlag(ProjectRole.TeamLead))
        {
            actions.Add("priority");
            actions.Add("deadline");
        }

        // ReSharper disable once InvertIf
        if (roles.HasFlag(ProjectRole.Tester) && bug.State == BugState.OnReview)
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
        var profileKind = principal.FindFirstValue("profile_kind");

        if (principal.Identity?.IsAuthenticated != true || profileKind is not ("user" or "admin") ||
            !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return BugActionStatus.Unauthorized;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Shared(db, $"account:{profileKind}:{userId}", ct);

        var profile = await sessionService.GetCurrentProfileAsync(principal, ct);
        
        if (profile is null)
            return BugActionStatus.Unauthorized;
        
        if (profile.IsAdmin)
            return BugActionStatus.Forbidden;

        
        await TransactionAdvisoryLocks.Shared(db, $"project:{projectId}", ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"bug:{bugId}", ct);

        var card = await db.Bugs
            // ReSharper disable once EntityFramework.UnsupportedServerSideFunctionCall
            .SelectMany(
                bug => bug.Project.Members,
                (bug, member) => new { bug, member }
            )
            .Where(x =>
                x.bug.ProjectId == projectId &&
                x.bug.Id == bugId &&
                !x.bug.Project.IsArchived &&
                x.member.UserId == profile.Id &&
                x.member.IsActive)
            .Select(x => new
            {
                Bug = x.bug,
                MemberId = x.member.Id,
                x.member.Roles
            })
            .SingleOrDefaultAsync(ct);

        if (card is null)
            return BugActionStatus.NotFound;

        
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

        db.Histories.Add(CreateHistory(
            HistoryProperty.Assignee, card.Bug.AssigneeId?.ToString(), assigneeId.ToString()));
        card.Bug.AssigneeId = assigneeId;

        if (card.Bug.State == BugState.Waiting)
        {
            db.Histories.Add(CreateHistory(HistoryProperty.State, nameof(BugState.Waiting), nameof(BugState.InWork)));
            card.Bug.State = BugState.InWork;
        }

        card.Bug.Version++;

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

        
        History CreateHistory(HistoryProperty property, string? oldValue, string newValue) => new()
        {
            ProjectId = projectId,
            BugId = bugId,
            ActorId = card.MemberId,
            OperationId = operationId,
            Property = property,
            OldValue = oldValue,
            NewValue = newValue,
            CreatedAt = createdAt
        };
    }

    private static BugActionStatus GetAssignmentStatus(AssignmentAction action, BugState state, ProjectRole roles)
    {
        var requiredRole = action == AssignmentAction.Take ? ProjectRole.Developer : ProjectRole.TeamLead;
        if (!roles.HasFlag(requiredRole)) return BugActionStatus.Forbidden;

        var requiredState = action == AssignmentAction.Reassign ? BugState.InWork : BugState.Waiting;
        return state == requiredState ? BugActionStatus.Succeeded : BugActionStatus.Conflict;
    }
}