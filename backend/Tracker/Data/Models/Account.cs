using Microsoft.AspNetCore.Identity;

namespace Tracker.Data.Models;

public abstract class Account
{
    public Guid Id { get; private set; }
    public string Login { get; private set; } = null!;
    public string NormalizedLogin { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public DateTime RegisteredAt { get; private set; }

    protected Account() { }

    protected Account(string login, string displayName)
    {
        Login = login.Trim();
        DisplayName = displayName.Trim();
    }

    public bool CheckPassword(string password, IPasswordHasher<object> hasher) =>
        hasher.VerifyHashedPassword(this, PasswordHash, password) != PasswordVerificationResult.Failed;

    public void SetPassword(string password, IPasswordHasher<object> hasher) =>
        PasswordHash = hasher.HashPassword(this, password);
}