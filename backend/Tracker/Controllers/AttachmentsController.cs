using Microsoft.AspNetCore.Mvc;
using Tracker.Services;
using Tracker.Services.Accounts;

namespace Tracker.Controllers;


[ApiController]
[Route("api/attachments")]
public sealed class AttachmentsController(AttachmentService attachmentService, SessionService sessionService) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> DownloadAsync(Guid id, CancellationToken ct = default)
    {
        var profile = await sessionService.GetCurrentProfileAsync(User, ct);
        if (profile is null)
            return Unauthorized(new { status = 401, detail = "Не выполнен вход" });

        var file = await attachmentService.GetAttachmentAsync(id, profile, ct);
        if (file is null)
            return NotFound();

        return File(file.Bytes, "application/octet-stream", file.FileName);
    }
}