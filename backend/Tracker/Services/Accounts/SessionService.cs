using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.DTOs;
using Tracker.Infrastructure;

namespace Tracker.Services.Accounts;

public sealed class SessionService(TrackerDbContext db, PasswordHasher<object> hasher)
{
    public async Task<AuthenticatedSession?> AuthenticateAdminAsync(
        SignInRequest signInRequest,
        CancellationToken ct = default)
    {
        var normalizedLogin = signInRequest.Login!.Trim().ToLowerInvariant();

        var admin = await db.AdminAccounts.AsNoTracking()
            .SingleOrDefaultAsync(a => a.NormalizedLogin == normalizedLogin, ct);


        if (admin is null) return null;

        var verificationResult = hasher.VerifyHashedPassword(admin, admin.PasswordHash, signInRequest.Password!);
        
        if (verificationResult == PasswordVerificationResult.Failed) return null;


        var profile = new AccountProfile(admin.Id, admin.Login, admin.DisplayName, true);
        
        return new AuthenticatedSession(profile, GetCredentialVersion(admin.PasswordHash));
    }

    public async Task<AuthenticatedSession?> AuthenticateUserAsync(
        SignInRequest signInRequest,
        CancellationToken ct = default)
    {
        var normalizedLogin = signInRequest.Login!.Trim().ToLowerInvariant();
        
        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(u => u.NormalizedLogin == normalizedLogin, ct);
        
        if (user is null) return null;

        var verificationResult = hasher.VerifyHashedPassword(null!, user.PasswordHash, signInRequest.Password!);
        if (verificationResult == PasswordVerificationResult.Failed) return null;
        
        var profile = new AccountProfile(user.Id, user.Login, user.DisplayName, false);
        return new AuthenticatedSession(profile, GetCredentialVersion(user.PasswordHash));
    }
    
    internal sealed record SessionIdentity(Guid Id, bool IsAdmin, string CredentialVersion)
    {
        internal string LockKey => $"account:{(IsAdmin ? "admin" : "user")}:{Id}";
    }
    
    internal static SessionIdentity? ReadSession(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true) return null;

        var kind = principal.FindFirstValue("profile_kind");
        var version = principal.FindFirstValue("credential_version");

        if (kind is not ("user" or "admin") || version is null) return null;
        // ReSharper disable once ConvertIfStatementToReturnStatement
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return null;

        return new SessionIdentity(id, kind == "admin", version);
    }
    
    internal async Task<AccountProfile?> GetProfileForWriteAsync(
        SessionIdentity session,
        CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Для блокировки учётной записи нужна открытая транзакция.");

        await TransactionAdvisoryLocks.Shared(db, session.LockKey, ct);
        return await GetProfileAsync(session, ct);
    }
    
    public async Task<AccountProfile?> GetCurrentProfileAsync(
        ClaimsPrincipal principal,
        CancellationToken ct = default)
    {
        var session = ReadSession(principal);
        return session is null ? null : await GetProfileAsync(session, ct);
    }

    private Task<AccountProfile?> GetProfileAsync(SessionIdentity session, CancellationToken ct) =>
        session.IsAdmin
            ? GetCurrentAdminAsync(session.CredentialVersion, session.Id, ct)
            : GetCurrentUserAsync(session.CredentialVersion, session.Id, ct);
    
    private async Task<AccountProfile?> GetCurrentUserAsync(
        string credentialVersion,
        Guid userId,
        CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(a => a.Id == userId, ct);
        if (user is null) return null;
        
        // ReSharper disable once ConvertIfStatementToReturnStatement
        if (!string.Equals(credentialVersion, GetCredentialVersion(user.PasswordHash))) return null;
        
        return new AccountProfile(user.Id, user.Login, user.DisplayName, false);
    }
    
    private async Task<AccountProfile?> GetCurrentAdminAsync(
        string credentialVersion,
        Guid adminId,
        CancellationToken ct = default)
    {
        var admin = await db.AdminAccounts.AsNoTracking().SingleOrDefaultAsync(ac => ac.Id == adminId, ct);
        if (admin is null) return null;
        
        // ReSharper disable once ConvertIfStatementToReturnStatement
        if (!string.Equals(credentialVersion, GetCredentialVersion(admin.PasswordHash))) return null;

        return new AccountProfile(admin.Id, admin.Login, admin.DisplayName, true);
    }

    public async Task<AuthenticatedSession?> ChangePasswordAsync(
        ClaimsPrincipal principal,
        ChangePasswordRequest request,
        CancellationToken ct = default)
    {
        var session = ReadSession(principal);
        if (session is null || session.IsAdmin) return null;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, session.LockKey, ct);

        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == session.Id, ct);
        if (user is null) return null;

        if (!string.Equals(session.CredentialVersion, GetCredentialVersion(user.PasswordHash))) return null;

        var passwordCheck = hasher.VerifyHashedPassword(null!, user.PasswordHash, request.CurrentPassword!);
        if (passwordCheck == PasswordVerificationResult.Failed) return null;

        user.PasswordHash = hasher.HashPassword(null!, request.NewPassword!);
        
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        
        var profile = new AccountProfile(user.Id, user.Login, user.DisplayName, false);
        return new AuthenticatedSession(profile, GetCredentialVersion(user.PasswordHash));
    }
    
    
    private static string GetCredentialVersion(string passwordHash) => 
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)));
}