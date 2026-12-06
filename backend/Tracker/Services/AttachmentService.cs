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
    internal async Task<BugActionStatus> GetUploadStatusAsync(
        Guid projectId,
        Guid? bugId,
        ProjectRole requiredRole,
        ClaimsPrincipal principal,
        CancellationToken ct)
    {
        var profile = await sessionService.GetCurrentProfileAsync(principal, ct);
        if (profile is null) return BugActionStatus.Unauthorized;
        if (profile.IsAdmin) return BugActionStatus.Forbidden;

        var roles = await db.Members
            .Where(m => m.ProjectId == projectId && m.UserId == profile.Id && m.IsActive && !m.Project.IsArchived)
            .Select(m => (int?)m.Roles).SingleOrDefaultAsync(ct);

        if (roles is null) return BugActionStatus.NotFound;
        if ((roles.Value & (int)requiredRole) != (int)requiredRole) return BugActionStatus.Forbidden;
        if (bugId is null) return BugActionStatus.Succeeded;

        var state = await db.Bugs.Where(b => b.ProjectId == projectId && b.Id == bugId)
            .Select(b => (BugState?)b.State).SingleOrDefaultAsync(ct);

        if (state is null) return BugActionStatus.NotFound;
        return state == BugState.Closed ? BugActionStatus.Conflict : BugActionStatus.Succeeded;
    }

    internal static Attachment CreateAttachment(UploadedFile file) => new()
    {
        FileName = file.FileName,
        ContentType = "application/octet-stream",
        Bytes = file.Bytes
    };
    
    
    public Task<DownloadAttachmentResponse?> GetAttachmentAsync(
        Guid attachmentId,
        AccountProfile profile,
        CancellationToken ct = default)
    {
        var projectIds = db.Projects.Where(p =>
                !p.IsArchived && (profile.IsAdmin || p.Members.Any(m => m.UserId == profile.Id && m.IsActive)))
            .Select(p => p.Id);

        return db.Attachments.AsNoTracking()
            .Where(a => a.Id == attachmentId)
            .Where(a => projectIds.Contains(
                a.BugId != null ? a.Bug!.ProjectId : a.ReportId != null ? a.Report!.ProjectId : a.Comment!.ProjectId))
            .Select(a => new DownloadAttachmentResponse(a.FileName, a.Bytes)).SingleOrDefaultAsync(ct);
    }
}