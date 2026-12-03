using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.DTOs;

namespace Tracker.Services;


public sealed class AttachmentService(TrackerDbContext db)
{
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