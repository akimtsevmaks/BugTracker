using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.DTOs;
using Tracker.Services.Accounts;

namespace Tracker.Services;

public sealed class AttachmentService(TrackerDbContext db, SessionService sessionService)
{
    public async Task<Outcome> CheckUploadAsync(
        Guid projectId,
        Guid? bugId,
        ProjectRole requiredRole,
        ClaimsPrincipal principal,
        CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(principal, ct);

        if (profile is null) return Outcome.SignedOut;
        if (profile.IsAdmin) return Outcome.Forbidden;

        var roles = await db.Memberships
            .Where(m => m.ProjectId == projectId && m.UserId == profile.Id && m.IsActive && !m.Project.IsArchived)
            .Select(m => (ProjectRole?)m.Roles)
            .SingleOrDefaultAsync(ct);

        if (roles is null) return Outcome.NotFound;
        if ((roles.Value & requiredRole) != requiredRole) return Outcome.Forbidden;
        if (bugId is null) return Outcome.Done;

        var state = await db.Bugs
            .Where(b => b.ProjectId == projectId && b.Id == bugId)
            .Select(b => (BugState?)b.State)
            .SingleOrDefaultAsync(ct);

        if (state is null) return Outcome.NotFound;

        return state == BugState.Closed ? Outcome.Conflict : Outcome.Done;
    }

    public Task<DownloadAttachmentResponse?> GetAttachmentAsync(
        Guid attachmentId,
        AccountProfile profile,
        CancellationToken ct = default)
    {
        var projectIds = db.Projects
            .Where(p => !p.IsArchived && (profile.IsAdmin || p.Memberships.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(p => p.Id);

        return db.Attachments.AsNoTracking()
            .Where(a => a.Id == attachmentId)
            .Where(a => projectIds.Contains(
                a.BugId != null ? a.Bug!.ProjectId : a.ReportId != null ? a.Report!.ProjectId : a.Comment!.ProjectId))
            .Select(a => new DownloadAttachmentResponse(a.FileName, a.Bytes))
            .SingleOrDefaultAsync(ct);
    }

    internal static List<Attachment> CreateAttachments(IEnumerable<UploadedFile> files) =>
        files.Select(file => new Attachment(file.FileName, file.Bytes)).ToList();
}