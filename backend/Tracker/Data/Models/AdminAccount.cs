namespace Tracker.Data.Models;

public sealed class AdminAccount : Account
{
    private AdminAccount() { }

    public AdminAccount(string login, string displayName) : base(login, displayName) { }
}