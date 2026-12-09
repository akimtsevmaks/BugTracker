namespace Tracker.Data.Models;

public sealed class Notification
{
    private Notification() { }

    internal Notification(Guid userId, Guid bugId, string text, DateTime createdAt)
    {
        UserId = userId;
        BugId = bugId;
        Text = text;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid BugId { get; private set; }
    public string Text { get; private set; } = null!;
    public bool IsRead { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public Bug Bug { get; private set; } = null!;
    public User User { get; private set; } = null!;

    public void MarkRead() => IsRead = true;
}