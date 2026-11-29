using Microsoft.EntityFrameworkCore;
using Tracker.Data;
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

    public async Task<List<ProjectSummaryResponse>> GetProjectAsync(
        AccountProfile profile,
        CancellationToken ct = default) => 
        await db.Projects.AsNoTracking()
            .Where(p => !p.IsArchived && (profile.IsAdmin || p.Members.Any(m => m.UserId == profile.Id && m.IsActive)))
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Select(p => new ProjectSummaryResponse(p.Id, p.Name, p.Description, p.RepositoryUrl)).ToListAsync(ct);
}