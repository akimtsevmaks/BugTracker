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
        var project = new Project
        {
            Name = request.Name!.Trim(),
            Description = request.Description!.Trim(),
            RepositoryUrl = request.RepositoryUrl!.Trim(),
            IsArchived = false,
        };
        
        db.Projects.Add(project);
        await db.SaveChangesAsync(ct);
        
        return new CreateProjectResponse(project.Id);
    }

    public async Task<List<ProjectSummaryResponse>> GetProjectsAsync(
        AccountProfile profile,
        CancellationToken ct = default) => 
        await db.Projects.AsNoTracking()
            .Where(p => !p.IsArchived && (profile.IsAdmin || p.Members.Any(m => m.UserId == profile.Id && m.IsActive)))
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new ProjectSummaryResponse(p.Id, p.Name, p.Description, p.RepositoryUrl)).ToListAsync(ct);

    public async Task<ProjectDetailsResponse?> GetProjectDetailsAsync(
        Guid projectId,
        AccountProfile profile,
        CancellationToken ct = default)
    {
        var project = await db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId && !p.IsArchived &&
                        (profile.IsAdmin || p.Members.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.Description,
                p.RepositoryUrl,
                Membership = p.Members.Where(m => m.UserId == profile.Id && m.IsActive)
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
        if (project is null) return false;

        if (request.Name is not null) project.Name = request.Name.Trim();
        if (request.Description is not null) project.Description = request.Description.Trim();
        if (request.RepositoryUrl is not null) project.RepositoryUrl = request.RepositoryUrl.Trim();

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
        if (project is null) return false;

        project.IsArchived = true;
        
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return true;
    }

    public async Task<List<ProjectMemberResponse>?> GetProjectMembersAsync(
        Guid projectId,
        AccountProfile profile,
        CancellationToken ct = default)
    {
        var members = await db.Projects.AsNoTracking()
            .Where(p => p.Id == projectId && !p.IsArchived &&
                        (profile.IsAdmin || p.Members.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(p => p.Members.OrderBy(m => m.User.DisplayName).ThenBy(m => m.Id)
                .Select(m => new
                {
                    m.Id,
                    m.UserId,
                    m.User.Login,
                    m.User.DisplayName,
                    m.IsActive,
                    m.Roles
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
                roles);
        }).ToList();
    }

    public async Task<AddProjectMemberResult> AddProjectMemberAsync(
        Guid projectId,
        AddProjectMemberRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);

        var projectExists = await db.Projects.AnyAsync(p => p.Id == projectId && !p.IsArchived, ct);
        if (!projectExists)
            return new AddProjectMemberResult(AddProjectMemberStatus.ProjectNotFound);
        
        var userId = request.UserId!.Value;
        var userExists = await db.Users.AnyAsync(u => u.Id == userId, ct);
        if (!userExists)
            return new AddProjectMemberResult(AddProjectMemberStatus.UserNotFound);
        
        var member = await db.Members.SingleOrDefaultAsync(m => m.ProjectId == projectId && m.UserId == userId, ct);
        if (member?.IsActive == true)
            return new AddProjectMemberResult(AddProjectMemberStatus.AlreadyActive);


        var roleMask =
            request.Roles!.Aggregate(0, (current, roleName) => current | (int)Enum.Parse<ProjectRole>(roleName));

        if (member is null)
        {
            member = new Member
            {
                ProjectId = projectId,
                UserId = userId
            };
            db.Members.Add(member);
        }

        member.Roles = roleMask;
        member.IsActive = true;
        
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new AddProjectMemberResult(AddProjectMemberStatus.Added, member.Id);
    }

    public async Task<ChangeProjectMemberRolesResult> ChangeProjectMemberRolesAsync(
        Guid projectId,
        Guid memberId,
        ChangeProjectMemberRolesRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);

        var member = await db.Members.SingleOrDefaultAsync(m =>
            m.ProjectId == projectId && m.Id == memberId && m.IsActive && !m.Project.IsArchived, ct);
        if (member is null)
            return new ChangeProjectMemberRolesResult(ChangeProjectMemberRolesStatus.MemberNotFound);

        var newRoles = request.Roles!.Aggregate(0, (current, roleName) => current | (int)Enum.Parse<ProjectRole>(roleName));
        
        var removedRoles = member.Roles & ~newRoles;
        
        var blockers = await GetBlockersAsync(projectId, memberId, removedRoles, request.ShowAllBlockers, ct);

        if (blockers.Count > 0)
            return new ChangeProjectMemberRolesResult(ChangeProjectMemberRolesStatus.OutstandingTasks, blockers);

        member.Roles = newRoles;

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
        
        var member = await db.Members.SingleOrDefaultAsync(m =>
            m.ProjectId == projectId && m.Id == memberId && m.IsActive && !m.Project.IsArchived, ct);
        if (member is null)
            return new ChangeProjectMemberRolesResult(ChangeProjectMemberRolesStatus.MemberNotFound);

        var blockers = await GetBlockersAsync(projectId, memberId, member.Roles, showAllBlockers, ct);
        
        if (blockers.Count > 0)
            return new ChangeProjectMemberRolesResult(ChangeProjectMemberRolesStatus.OutstandingTasks, blockers);
        
        
        member.IsActive = false;
        
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        
        return new ChangeProjectMemberRolesResult(ChangeProjectMemberRolesStatus.Changed);
    }


    private async Task<List<ProjectMemberTaskBlocker>> GetBlockersAsync(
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
                .Where(b => b.ProjectId == projectId && b.AssigneeId == memberId &&
                            (b.State == BugState.InWork || b.State == BugState.OnReview))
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
                .Where(r => r.ProjectId == projectId && r.HandlerId == memberId && 
                            r.State == ReportState.InProcessing)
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
            .Select(p => profile.IsAdmin ? 0 : p.Members.Where(m => m.UserId == profile.Id && m.IsActive)
                    .Select(m => (int?)m.Roles).FirstOrDefault()).SingleOrDefaultAsync(ct);

        if (roles is null)
            return new DeveloperWorkloadResult(DeveloperWorkloadStatus.ProjectNotFound);

        if ((roles.Value & (int)ProjectRole.TeamLead) == 0)
            return new DeveloperWorkloadResult(DeveloperWorkloadStatus.Forbidden);

        
        var developers = await db.Members.AsNoTracking()
            .Where(m => m.ProjectId == projectId && m.IsActive && (m.Roles & (int)ProjectRole.Developer) != 0)
            .OrderBy(m => m.User.DisplayName).ThenBy(m => m.Id)
            .Skip(offset).Take(limit)
            .Select(m => new DeveloperWorkloadResponse(
                m.Id,
                m.User.DisplayName,
                m.BugMembers.Count(b => b.State == BugState.InWork),
                m.BugMembers.Count(b => b.State == BugState.OnReview),
                m.BugMembers.Count(b => b.State == BugState.Closed),
                m.BugMembers.Where(b => b.State == BugState.InWork || b.State == BugState.OnReview).Min(b => b.Deadline)))
            .ToListAsync(ct);

        await transaction.CommitAsync(ct);
        return new DeveloperWorkloadResult(DeveloperWorkloadStatus.Success, developers);
    }
}