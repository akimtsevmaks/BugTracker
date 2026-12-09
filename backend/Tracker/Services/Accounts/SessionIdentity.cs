namespace Tracker.Services.Accounts;

public sealed record SessionIdentity(Guid Id, bool IsAdmin, string CredentialVersion)
{
    public string LockKey => $"account:{(IsAdmin ? "admin" : "user")}:{Id}";
}