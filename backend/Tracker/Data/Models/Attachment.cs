namespace Tracker.Data.Models;

public sealed class Attachment
{
    private Attachment() { }

    public Attachment(string fileName, byte[] bytes)
    {
        FileName = fileName;
        Bytes = bytes;
        ContentType = "application/octet-stream";
    }

    public Guid Id { get; private set; }
    public Guid? BugId { get; private set; }
    public Guid? ReportId { get; private set; }
    public Guid? CommentId { get; private set; }
    public string FileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public byte[] Bytes { get; private set; } = null!;

    public Bug? Bug { get; private set; }
    public Comment? Comment { get; private set; }
    public Report? Report { get; private set; }
}