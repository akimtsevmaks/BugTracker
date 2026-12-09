namespace Tracker.Data.Models;

public sealed class User : Account
{
    public bool IsActive { get; private set; } = true;
    public UserPhoto? Photo { get; private set; }

    private User() { }

    public User(string login, string displayName) : base(login, displayName) { }
    
    public ICollection<Membership> Memberships { get; } = [];
    public ICollection<Notification> Notifications { get; } = [];

    internal bool TryDeactivate(bool hasOutstandingTasks)
    {
        if (hasOutstandingTasks) return false;
        foreach (var membership in Memberships)
            membership.Deactivate();
        IsActive = false;
        return true;
    }

    public Notification Receive(Guid bugId, string text, DateTime createdAt)
    {
        var notification = new Notification(Id, bugId, text, createdAt);
        Notifications.Add(notification);
        return notification;
    }

    public void SetPhoto(UserPhoto? photo)
    {
        if (Photo is null || photo is null)
            Photo = photo;
        else
            Photo.ReplaceWith(photo);
    }
}