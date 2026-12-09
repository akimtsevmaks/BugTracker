using System.Data;
using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.DTOs;
using Tracker.Infrastructure;

namespace Tracker.Services;

public sealed class ProjectService(TrackerDbContext db, TaskBlockerService taskBlockerService)
{
    public async Task<CreateProjectResponse> CreateProjectAsync(
        CreateProjectRequest request,
        CancellationToken ct = default)
    {
        var project = new Project(request.Name!, request.Description!, request.RepositoryUrl!);

        db.Projects.Add(project);
        await db.SaveChangesAsync(ct);

        return new CreateProjectResponse(project.Id);
    }

    public Task<List<ProjectSummaryResponse>> GetProjectsAsync(AccountProfile profile, CancellationToken ct = default) =>
        db.Projects.AsNoTracking()
            .Where(p => !p.IsArchived && (profile.IsAdmin || p.Memberships.Any(m => m.UserId == profile.Id && m.IsActive)))
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new ProjectSummaryResponse(p.Id, p.Name, p.Description, p.RepositoryUrl))
            .ToListAsync(ct);

    public async Task<ProjectDetailsResponse?> GetProjectDetailsAsync(
        Guid projectId,
        AccountProfile profile,
        CancellationToken ct = default)
    {
        var project = await db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId && !p.IsArchived &&
                        (profile.IsAdmin || p.Memberships.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.Description,
                p.RepositoryUrl,
                Membership = p.Memberships
                    .Where(m => m.UserId == profile.Id && m.IsActive)
                    .Select(m => new { m.Id, m.Roles })
                    .FirstOrDefault(),
                Waiting = p.Bugs.Count(b => b.State == BugState.Waiting),
                InWork = p.Bugs.Count(b => b.State == BugState.InWork),
                OnReview = p.Bugs.Count(b => b.State == BugState.OnReview),
                Closed = p.Bugs.Count(b => b.State == BugState.Closed)
            })
            .SingleOrDefaultAsync(ct);

        if (project is null) return null;

        var roles = profile.IsAdmin ? ProjectRole.None : project.Membership?.Roles ?? ProjectRole.None;

        return new ProjectDetailsResponse(
            project.Id,
            project.Name,
            project.Description,
            project.RepositoryUrl,
            profile.IsAdmin ? null : project.Membership?.Id,
            GetRoleNames(roles),
            profile.IsAdmin,
            new ProjectBugCounts(project.Waiting, project.InWork, project.OnReview, project.Closed));
    }

    public async Task<bool> UpdateProjectAsync(
        Guid projectId,
        UpdateProjectRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);

        var project = await db.Projects.SingleOrDefaultAsync(p => p.Id == projectId && !p.IsArchived, ct);

        if (project is null || !project.Update(request.Name, request.Description, request.RepositoryUrl))
            return false;

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return true;
    }

    public async Task<bool> ArchiveProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);

        var project = await db.Projects.SingleOrDefaultAsync(p => p.Id == projectId && !p.IsArchived, ct);
        if (project is null || !project.Archive()) return false;

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return true;
    }

    public async Task<List<ProjectMemberResponse>?> GetMembersAsync(
        Guid projectId,
        AccountProfile profile,
        CancellationToken ct = default)
    {
        var visiblePhotos = db.Users
            .Where(u => u.Photo != null &&
                        (profile.IsAdmin || u.Id == profile.Id ||
                         u.Memberships.Any(m => m.IsActive && !m.Project.IsArchived &&
                                                m.Project.Memberships.Any(v => v.UserId == profile.Id && v.IsActive))));

        var members = await db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId && !p.IsArchived &&
                        (profile.IsAdmin || p.Memberships.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(p => p.Memberships
                .OrderBy(m => m.User.DisplayName).ThenBy(m => m.Id)
                .Select(m => new
                {
                    m.Id,
                    m.UserId,
                    m.User.Login,
                    m.User.DisplayName,
                    m.IsActive,
                    m.Roles,
                    HasPhoto = visiblePhotos.Any(u => u.Id == m.UserId)
                }).ToList())
            .SingleOrDefaultAsync(ct);

        return members?.Select(m => new ProjectMemberResponse(
            m.Id,
            m.UserId,
            m.Login,
            m.DisplayName,
            m.IsActive,
            GetRoleNames(m.Roles),
            m.HasPhoto ? $"/api/users/{m.UserId}/photo" : null)).ToList();
    }

    public async Task<CommandResult> AddMemberAsync(
        Guid projectId,
        AddProjectMemberRequest request,
        CancellationToken ct = default)
    {
        var userId = request.UserId!.Value;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Shared(db, $"account:user:{userId}", ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);

        var project = await db.Projects
            .Include(p => p.Memberships.Where(m => m.UserId == userId))
            .SingleOrDefaultAsync(p => p.Id == projectId && !p.IsArchived, ct);

        if (project is null) return new CommandResult(Outcome.NotFound);

        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);
        if (user is null) return new CommandResult(Outcome.UserNotFound);

        var outcome = project.AddMember(user, ParseRoles(request.Roles), out var member);
        if (outcome != Outcome.Done) return new CommandResult(outcome);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new CommandResult(Outcome.Done, member!.Id);
    }

    public async Task<QueryResult<List<ProjectMemberTaskBlocker>>> ChangeMemberRolesAsync(
        Guid projectId,
        Guid memberId,
        ChangeProjectMemberRolesRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);

        var member = await FindActiveMemberAsync(projectId, memberId, ct);
        if (member is null) return new QueryResult<List<ProjectMemberTaskBlocker>>(Outcome.NotFound);

        var roles = ParseRoles(request.Roles);

        var blockers = await taskBlockerService.FindAsync(
            projectId, memberId, member.RolesRemovedBy(roles), request.ShowAllBlockers, ct);

        var outcome = member.Project.ChangeMemberRoles(member, roles, blockers.Count > 0);
        if (outcome != Outcome.Done) return new QueryResult<List<ProjectMemberTaskBlocker>>(outcome, blockers);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new QueryResult<List<ProjectMemberTaskBlocker>>(Outcome.Done);
    }

    public async Task<QueryResult<List<ProjectMemberTaskBlocker>>> RemoveMemberAsync(
        Guid projectId,
        Guid memberId,
        bool showAllBlockers,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);

        var member = await FindActiveMemberAsync(projectId, memberId, ct);
        if (member is null) return new QueryResult<List<ProjectMemberTaskBlocker>>(Outcome.NotFound);

        var blockers = await taskBlockerService.FindAsync(projectId, memberId, member.Roles, showAllBlockers, ct);

        var outcome = member.Project.RemoveMember(member, blockers.Count > 0);
        if (outcome != Outcome.Done) return new QueryResult<List<ProjectMemberTaskBlocker>>(outcome, blockers);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new QueryResult<List<ProjectMemberTaskBlocker>>(Outcome.Done);
    }

    public async Task<QueryResult<List<DeveloperWorkloadResponse>>> GetDeveloperWorkloadAsync(
        Guid projectId,
        AccountProfile profile,
        PaginationRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);

        var roles = await db.Projects
            .Where(p => p.Id == projectId && !p.IsArchived)
            .Select(p => profile.IsAdmin
                ? (ProjectRole?)ProjectRole.None
                : p.Memberships
                    .Where(m => m.UserId == profile.Id && m.IsActive)
                    .Select(m => (ProjectRole?)m.Roles)
                    .FirstOrDefault())
            .SingleOrDefaultAsync(ct);

        if (roles is null) return new QueryResult<List<DeveloperWorkloadResponse>>(Outcome.NotFound);
        if ((roles.Value & ProjectRole.TeamLead) == 0) return new QueryResult<List<DeveloperWorkloadResponse>>(Outcome.Forbidden);

        var developers = await db.Memberships.AsNoTracking()
            .Where(m => m.ProjectId == projectId && m.IsActive && m.User.IsActive &&
                        (m.Roles & ProjectRole.Developer) == ProjectRole.Developer)
            .OrderBy(m => m.User.DisplayName).ThenBy(m => m.Id)
            .Skip(request.Offset ?? 0).Take(request.Limit ?? 100)
            .Select(m => new
            {
                m.Id,
                m.UserId,
                m.User.DisplayName,
                HasPhoto = m.User.Photo != null,
                InWork = m.AssignedBugs.Count(b => b.State == BugState.InWork),
                OnReview = m.AssignedBugs.Count(b => b.State == BugState.OnReview),
                Closed = m.AssignedBugs.Count(b => b.State == BugState.Closed),
                NearestDeadline = m.AssignedBugs
                    .Where(b => b.State == BugState.InWork || b.State == BugState.OnReview)
                    .Min(b => b.Deadline)
            })
            .ToListAsync(ct);

        await transaction.CommitAsync(ct);

        var workload = developers
            .Select(d => new DeveloperWorkloadResponse(
                d.Id,
                d.DisplayName,
                d.InWork,
                d.OnReview,
                d.Closed,
                d.NearestDeadline,
                d.UserId,
                d.HasPhoto ? $"/api/users/{d.UserId}/photo" : null))
            .ToList();

        return new QueryResult<List<DeveloperWorkloadResponse>>(Outcome.Done, workload);
    }

    private Task<Membership?> FindActiveMemberAsync(Guid projectId, Guid memberId, CancellationToken ct) =>
        db.Memberships
            .Include(m => m.Project)
            .SingleOrDefaultAsync(m => m.ProjectId == projectId && m.Id == memberId && m.IsActive && !m.Project.IsArchived, ct);

    private static string[] GetRoleNames(ProjectRole roles) =>
        new[] { ProjectRole.Developer, ProjectRole.Tester, ProjectRole.TeamLead }
            .Where(role => (roles & role) != 0)
            .Select(role => role.ToString())
            .ToArray();

    private static ProjectRole ParseRoles(string[]? names)
    {
        var roles = ProjectRole.None;

        foreach (var name in names ?? [])
        {
            if (!Enum.TryParse<ProjectRole>(name, out var role) || role == ProjectRole.None || !Enum.IsDefined(role))
                return ProjectRole.None;

            roles |= role;
        }

        return roles;
    }
}