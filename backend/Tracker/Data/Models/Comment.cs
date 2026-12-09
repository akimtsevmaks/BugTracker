using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class Comment
{
    private Comment() { }

    internal Comment(Bug bug, Membership author, string text, IEnumerable<Attachment> attachments)
    {
        Bug = bug;
        BugId = bug.Id;
        ProjectId = bug.ProjectId;
        Author = author;
        AuthorId = author.Id;
        Text = text.Trim();
        CreatedAt = DateTime.UtcNow;
        _attachments.AddRange(attachments);
    }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid BugId { get; private set; }
    public Guid AuthorId { get; private set; }
    public string Text { get; private set; } = null!;
    public bool IsPinned { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private readonly List<Attachment> _attachments = [];
    public IReadOnlyCollection<Attachment> Attachments => _attachments;
    public Bug Bug { get; private set; } = null!;
    public Membership Author { get; private set; } = null!;

    public BugActionStatus Pin(Membership member) => SetPinned(member, true);
    public BugActionStatus Unpin(Membership member) => SetPinned(member, false);

    private BugActionStatus SetPinned(Membership member, bool pinned)
    {
        var access = Bug.CheckAction(BugAction.Pin, member);
        if (access != BugActionStatus.Succeeded) return access;

        IsPinned = pinned;
        return BugActionStatus.Succeeded;
    }
}