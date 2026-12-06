namespace Tracker.DTOs;

public sealed record UploadedFile(
    string FileName,
    byte[] Bytes
    );