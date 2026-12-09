using Microsoft.AspNetCore.Identity;

namespace Tracker.Data.Models;

public abstract class Account
{
    private static readonly PasswordHasher<object> Hasher = new();

    protected Account() { }

    protected Account(string login, string displayName)
    {
        Login = login.Trim();
        DisplayName = displayName.Trim();
    }

    public Guid Id { get; private set; }
    public string Login { get; private set; } = null!;
    public string NormalizedLogin { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public DateTime RegisteredAt { get; private set; }

    public static string NormalizeLogin(string login) => login.Trim().ToLowerInvariant();

    public bool CheckPassword(string password) =>
        Hasher.VerifyHashedPassword(this, PasswordHash, password) != PasswordVerificationResult.Failed;

    public void SetPassword(string password) => PasswordHash = Hasher.HashPassword(this, password);
}