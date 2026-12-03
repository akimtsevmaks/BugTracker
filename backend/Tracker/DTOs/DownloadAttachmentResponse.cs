namespace Tracker.DTOs;

public sealed record DownloadAttachmentResponse(
    string FileName,
    byte[] Bytes
    );