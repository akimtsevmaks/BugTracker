using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Data.Models;
using Tracker.DTOs;
using Tracker.Infrastructure;

namespace Tracker.Services.Accounts;

public sealed class SessionService(TrackerDbContext db)
{
    public async Task<AuthenticatedSession?> AuthenticateAdminAsync(
        SignInRequest request,
        CancellationToken ct = default)
    {
        var login = Account.NormalizeLogin(request.Login!);

        var admin = await db.Administrators.AsNoTracking()
            .SingleOrDefaultAsync(a => a.NormalizedLogin == login, ct);

        if (admin is null || !admin.CheckPassword(request.Password!)) return null;

        return CreateSession(admin, false);
    }

    public async Task<AuthenticatedSession?> AuthenticateUserAsync(
        SignInRequest request,
        CancellationToken ct = default)
    {
        var login = Account.NormalizeLogin(request.Login!);

        var found = await db.Users.AsNoTracking()
            .Where(u => u.IsActive && u.NormalizedLogin == login)
            .Select(u => new { User = u, HasPhoto = u.Photo != null })
            .SingleOrDefaultAsync(ct);

        if (found is null || !found.User.CheckPassword(request.Password!)) return null;

        return CreateSession(found.User, found.HasPhoto);
    }

    public static SessionIdentity? ReadSession(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true) return null;

        var kind = principal.FindFirstValue("profile_kind");
        var version = principal.FindFirstValue("credential_version");

        if (kind is not ("user" or "admin") || version is null) return null;
        // ReSharper disable once ConvertIfStatementToReturnStatement
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return null;

        return new SessionIdentity(id, kind == "admin", version);
    }

    public static ClaimsPrincipal CreatePrincipal(AuthenticatedSession session) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, session.Profile.Id.ToString()),
            new Claim("profile_kind", session.Profile.IsAdmin ? "admin" : "user"),
            new Claim("credential_version", session.CredentialVersion)
        ], CookieAuthenticationDefaults.AuthenticationScheme));

    public Task<AccountProfile?> GetCurrentProfileAsync(ClaimsPrincipal principal, CancellationToken ct = default)
    {
        var session = ReadSession(principal);

        return session is null ? Task.FromResult<AccountProfile?>(null) : LoadProfileAsync(session, ct);
    }

    internal async Task<AccountProfile?> GetProfileForWriteAsync(SessionIdentity session, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Для блокировки учётной записи нужна открытая транзакция");

        await TransactionAdvisoryLocks.Shared(db, session.LockKey, ct);

        return await LoadProfileAsync(session, ct);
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

        var found = await db.Users
            .Where(u => u.Id == session.Id && u.IsActive)
            .Select(u => new { User = u, HasPhoto = u.Photo != null })
            .SingleOrDefaultAsync(ct);

        if (found is null) return null;

        var user = found.User;

        if (session.CredentialVersion != GetCredentialVersion(user.PasswordHash)) return null;
        if (!user.CheckPassword(request.CurrentPassword!)) return null;

        user.SetPassword(request.NewPassword!);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return CreateSession(user, found.HasPhoto);
    }

    private async Task<AccountProfile?> LoadProfileAsync(SessionIdentity session, CancellationToken ct)
    {
        if (session.IsAdmin)
        {
            var admin = await db.Administrators.AsNoTracking()
                .SingleOrDefaultAsync(a => a.Id == session.Id, ct);

            if (admin is null || session.CredentialVersion != GetCredentialVersion(admin.PasswordHash)) return null;

            return CreateProfile(admin, false);
        }

        var found = await db.Users.AsNoTracking()
            .Where(u => u.Id == session.Id && u.IsActive)
            .Select(u => new { User = u, HasPhoto = u.Photo != null })
            .SingleOrDefaultAsync(ct);

        if (found is null || session.CredentialVersion != GetCredentialVersion(found.User.PasswordHash)) return null;

        return CreateProfile(found.User, found.HasPhoto);
    }

    private static AuthenticatedSession CreateSession(Account account, bool hasPhoto) =>
        new(CreateProfile(account, hasPhoto), GetCredentialVersion(account.PasswordHash));

    private static AccountProfile CreateProfile(Account account, bool hasPhoto) =>
        new(account.Id,
            account.Login,
            account.DisplayName,
            account is Administrator,
            account.RegisteredAt,
            hasPhoto ? $"/api/users/{account.Id}/photo" : null,
            account is not User { IsActive: false });

    private static string GetCredentialVersion(string passwordHash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)));
}