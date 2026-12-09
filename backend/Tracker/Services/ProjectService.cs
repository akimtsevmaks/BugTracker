using System.Data;
using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.DTOs;
using Tracker.Infrastructure;

namespace Tracker.Services;

public sealed class ProjectService(TrackerDbContext db)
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

    public async Task<List<ProjectSummaryResponse>> GetProjectsAsync(
        AccountProfile profile,
        CancellationToken ct = default) => 
        await db.Projects.AsNoTracking()
            .Where(p => !p.IsArchived && (profile.IsAdmin || p.Memberships.Any(m => m.UserId == profile.Id && m.IsActive)))
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new ProjectSummaryResponse(p.Id, p.Name, p.Description, p.RepositoryUrl)).ToListAsync(ct);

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
                Membership = p.Memberships.Where(m => m.UserId == profile.Id && m.IsActive)
                    .Select(m => new { m.Id, m.Roles }).FirstOrDefault(),
                Waiting = p.Bugs.Count(b => b.State == BugState.Waiting),
                InWork = p.Bugs.Count(b => b.State == BugState.InWork),
                OnReview = p.Bugs.Count(b => b.State == BugState.OnReview),
                Closed = p.Bugs.Count(b => b.State == BugState.Closed)
            }).SingleOrDefaultAsync(ct);

        if (project is null) return null;

        var roleMask = profile.IsAdmin ? 0 : project.Membership?.Roles ?? 0;
        var roles = Enum.GetValues<ProjectRole>()
            .Where(r => (roleMask & (int)r) != 0)
            .Select(r => r.ToString()).ToArray();

        return new ProjectDetailsResponse(
            project.Id,
            project.Name,
            project.Description,
            project.RepositoryUrl,
            profile.IsAdmin ? null : project.Membership?.Id,
            roles,
            profile.IsAdmin,
            new ProjectBugCounts(
                project.Waiting,
                project.InWork,
                project.OnReview,
                project.Closed));
    }

    public async Task<bool> UpdateProjectAsync(
        Guid projectId,
        UpdateProjectRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);
        
        var project = await db.Projects.SingleOrDefaultAsync(p => p.Id == projectId && !p.IsArchived, ct);
        if (project is null || !project.Update(request.Name, request.Description, request.RepositoryUrl)) return false;

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return true;
    }

    public async Task<bool> ArchiveProjectAsync(
        Guid projectId,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);
        
        var project = await db.Projects.SingleOrDefaultAsync(p => p.Id == projectId && !p.IsArchived, ct);
        if (project is null || !project.Archive()) return false;
        
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return true;
    }

    public async Task<List<ProjectMemberResponse>?> GetProjectMembersAsync(
        Guid projectId,
        AccountProfile profile,
        CancellationToken ct = default)
    {
        var visiblePhotos = db.Users.Where(UserPhoto.VisibleTo(profile.Id, profile.IsAdmin));
        var members = await db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId && !p.IsArchived &&
                        (profile.IsAdmin || p.Memberships.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(p => p.Memberships.OrderBy(m => m.User.DisplayName).ThenBy(m => m.Id)
                .Select(m => new
                {
                    m.Id,
                    m.UserId,
                    m.User.Login,
                    m.User.DisplayName,
                    m.IsActive,
                    m.Roles,
                    HasPhoto = visiblePhotos.Any(user => user.Id == m.UserId)
                }).ToList()).SingleOrDefaultAsync(ct);

        return members?.Select(m =>
        {
            var roles = Enum.GetValues<ProjectRole>()
                .Where(r => (m.Roles & (int)r) != 0)
                .Select(r => r.ToString()).ToArray();

            return new ProjectMemberResponse(
                m.Id,
                m.UserId,
                m.Login,
                m.DisplayName,
                m.IsActive,
                roles,
                m.HasPhoto ? AccountProfile.PhotoPath(m.UserId) : null);
        }).ToList();
    }

    public async Task<AddProjectMemberResult> AddProjectMemberAsync(
        Guid projectId,
        AddProjectMemberRequest request,
        CancellationToken ct = default)
    {
        var userId = request.UserId!.Value;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Shared(db, $"account:user:{userId}", ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);

        var project = await db.Projects.Include(p => p.Memberships.Where(m => m.UserId == userId))
            .SingleOrDefaultAsync(p => p.Id == projectId && !p.IsArchived, ct);
        if (project is null)
            return new AddProjectMemberResult(AddProjectMemberStatus.ProjectNotFound);
        
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);
        if (user is null)
            return new AddProjectMemberResult(AddProjectMemberStatus.UserNotFound);

        var status = project.AddMember(user, ParseRoles(request.Roles), out var member);
        if (status != AddProjectMemberStatus.Added) return new AddProjectMemberResult(status);
        
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new AddProjectMemberResult(AddProjectMemberStatus.Added, member!.Id);
    }

    public async Task<ChangeProjectMemberRolesResult> ChangeProjectMemberRolesAsync(
        Guid projectId,
        Guid memberId,
        ChangeProjectMemberRolesRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);

        var member = await db.Memberships.Include(m => m.Project).SingleOrDefaultAsync(m =>
            m.ProjectId == projectId && m.Id == memberId && m.IsActive && !m.Project.IsArchived, ct);
        if (member is null)
            return new ChangeProjectMemberRolesResult(ChangeProjectMemberRolesStatus.MemberNotFound);

        var newRoles = ParseRoles(request.Roles);
        var removedRoles = member.RolesRemovedBy(newRoles);
        var blockers = await GetBlockersAsync(projectId, memberId, (int)removedRoles, request.ShowAllBlockers, ct);
        var status = member.Project.ChangeMemberRoles(member, newRoles, blockers.Count > 0);
        if (status != ChangeProjectMemberRolesStatus.Changed)
            return new ChangeProjectMemberRolesResult(status, blockers);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new ChangeProjectMemberRolesResult(ChangeProjectMemberRolesStatus.Changed);
    }

    public async Task<ChangeProjectMemberRolesResult> RemoveProjectMemberAsync(
        Guid projectId,
        Guid memberId,
        bool showAllBlockers,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);
        
        var member = await db.Memberships.Include(m => m.Project).SingleOrDefaultAsync(m =>
            m.ProjectId == projectId && m.Id == memberId && m.IsActive && !m.Project.IsArchived, ct);
        if (member is null)
            return new ChangeProjectMemberRolesResult(ChangeProjectMemberRolesStatus.MemberNotFound);

        var blockers = await GetBlockersAsync(projectId, memberId, member.Roles, showAllBlockers, ct);
        
        var status = member.Project.RemoveMember(member, blockers.Count > 0);
        if (status != ChangeProjectMemberRolesStatus.Changed)
            return new ChangeProjectMemberRolesResult(status, blockers);
        
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        
        return new ChangeProjectMemberRolesResult(ChangeProjectMemberRolesStatus.Changed);
    }


    internal async Task<List<ProjectMemberTaskBlocker>> GetBlockersAsync(
        Guid projectId,
        Guid memberId,
        int roles,
        bool showAllBlockers,
        CancellationToken ct)
    {
        List<ProjectMemberTaskBlocker> blockers = [];
        
        
        if ((roles & (int)ProjectRole.Developer) != 0)
        {
            var bugs = await db.Bugs.AsNoTracking()
                .Where(Membership.CurrentDeveloperTasks(projectId, memberId))
                .OrderBy(b => b.Id).TakeIf(!showAllBlockers, 5)
                .Select(b => new
                {
                    b.Id,
                    b.Title,
                    b.State
                }).ToListAsync(ct);
            
            blockers.AddRange(bugs.Select(b => new ProjectMemberTaskBlocker(
                "bug",
                b.Id,
                b.Title,
                b.State.ToString())));
        }
        
        
        // ReSharper disable once InvertIf
        if ((roles & (int)ProjectRole.Tester) != 0)
        {
            var reports = await db.Reports.AsNoTracking()
                .Where(Membership.CurrentTesterTasks(projectId, memberId))
                .OrderBy(r => r.Id).TakeIf(!showAllBlockers, 10)
                .Select(r => new
                {
                    r.Id,
                    Title = r.Content.Substring(0, Math.Min(r.Content.Length, 128)),
                    r.State
                }).ToListAsync(ct);

            blockers.AddRange(reports.Select(r => new ProjectMemberTaskBlocker(
                "report",
                r.Id,
                r.Title,
                r.State.ToString())));
        }
        
        return blockers;
    }
    
    
    public async Task<DeveloperWorkloadResult> GetDeveloperWorkloadAsync(
        Guid projectId,
        AccountProfile profile,
        PaginationRequest request,
        CancellationToken ct = default)
    {
        var offset = request.Offset ?? 0;
        var limit = request.Limit ?? 100;

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);

        var roles = await db.Projects
            .Where(p => p.Id == projectId && !p.IsArchived)
            .Select(p => profile.IsAdmin ? 0 : p.Memberships.Where(m => m.UserId == profile.Id && m.IsActive)
                    .Select(m => (int?)m.Roles).FirstOrDefault()).SingleOrDefaultAsync(ct);

        if (roles is null)
            return new DeveloperWorkloadResult(DeveloperWorkloadStatus.ProjectNotFound);

        if ((roles.Value & (int)ProjectRole.TeamLead) == 0)
            return new DeveloperWorkloadResult(DeveloperWorkloadStatus.Forbidden);

        var workload = await db.Memberships.AsNoTracking()
            .Where(Project.ActiveMembers(projectId, ProjectRole.Developer))
            .OrderBy(m => m.User.DisplayName).ThenBy(m => m.Id)
            .Skip(offset).Take(limit)
            .Select(Project.GetDeveloperLoad())
            .ToListAsync(ct);

        await transaction.CommitAsync(ct);
        var developers = workload.Select(load => new DeveloperWorkloadResponse(
            load.MembershipId, load.DisplayName, load.InWork, load.OnReview, load.Closed,
            load.NearestDeadline, load.UserId, load.HasPhoto ? AccountProfile.PhotoPath(load.UserId) : null)).ToList();
        return new DeveloperWorkloadResult(DeveloperWorkloadStatus.Success, developers);
    }

    private static ProjectRole ParseRoles(string[]? names)
    {
        ProjectRole roles = 0;
        foreach (var name in names ?? [])
        {
            if (!Enum.TryParse<ProjectRole>(name, out var role) || !Enum.IsDefined(role)) return 0;
            roles |= role;
        }
        return roles;
    }
}