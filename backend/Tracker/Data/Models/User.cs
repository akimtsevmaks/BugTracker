namespace Tracker.Data.Models;

public sealed class User : Account
{
    private User() { }

    public User(string login, string displayName) : base(login, displayName) { }

    public bool IsActive { get; private set; } = true;

    public UserPhoto? Photo { get; private set; }
    public ICollection<Membership> Memberships { get; } = [];
    public ICollection<Notification> Notifications { get; } = [];

    public bool TryDeactivate(bool hasOpenTasks)
    {
        if (hasOpenTasks) return false;

        foreach (var membership in Memberships)
            membership.Deactivate();

        IsActive = false;
        return true;
    }

    public void Receive(Guid bugId, string text, DateTime createdAt) =>
        Notifications.Add(new Notification(Id, bugId, text, createdAt));

    internal void SetPhoto(UserPhoto photo)
    {
        if (Photo is not null)
            throw new InvalidOperationException("У пользователя уже есть фотография");

        Photo = photo;
    }
}