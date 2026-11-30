using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.DTOs;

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
}