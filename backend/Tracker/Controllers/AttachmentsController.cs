using Microsoft.AspNetCore.Mvc;
using Tracker.Services;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;

[ApiController]
[Route("api/attachments")]
public sealed class AttachmentsController(AttachmentService attachmentService, SessionService sessionService)
    : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<ActionResult> DownloadAttachmentAsync(Guid id, CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);

        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        var attachment = await attachmentService.GetAttachmentAsync(id, profile, ct);

        if (attachment is null)
            return NotFound();

        return File(attachment.Bytes, "application/octet-stream", attachment.FileName);
    }
}