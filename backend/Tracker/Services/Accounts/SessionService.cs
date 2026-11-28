using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.DTOs;

namespace Tracker.Services.Accounts;

public sealed class SessionService(
    TrackerDbContext db,
    PasswordHasher<object> hasher)
{
    public async Task<AuthenticatedSession?> AuthenticateAdminAsync(
        SignInRequest signInRequest,
        CancellationToken ct = default)
    {
        var admin = await db.AdminAccounts.AsNoTracking()
            .SingleOrDefaultAsync(aa => aa.NormalizedLogin == signInRequest.Login!.Trim().ToLower(), ct);

        if (admin is null) return null;

        var verificationResult = hasher.VerifyHashedPassword(admin, admin.PasswordHash, signInRequest.Password!);
        
        if (verificationResult == PasswordVerificationResult.Failed) return null;


        var profile = new AccountProfile(admin.Id, admin.Login, admin.DisplayName, true);
        
        return new AuthenticatedSession(profile, GetCredentialVersion(admin.PasswordHash));
    }

    public async Task<AccountProfile?> GetCurrentAdminAsync(
        ClaimsPrincipal principal,
        CancellationToken ct = default)
    {
        if (principal.Identity?.IsAuthenticated != true) return null;

        var profileKind = principal.FindFirstValue("profile_kind");
        var credentialVersion = principal.FindFirstValue("credential_version");
        var accountId = principal.FindFirstValue(ClaimTypes.NameIdentifier);

        if (profileKind != "admin" || !Guid.TryParse(accountId, out var adminId) || credentialVersion is null)
            return null;

        var admin = await db.AdminAccounts.AsNoTracking().SingleOrDefaultAsync(ac => ac.Id == adminId, ct);
        if (admin is null) return null;
        
        // ReSharper disable once ConvertIfStatementToReturnStatement
        if (!string.Equals(credentialVersion, GetCredentialVersion(admin.PasswordHash))) return null;

        return new AccountProfile(admin.Id, admin.Login, admin.DisplayName, true);
    }
    
    
    private static string GetCredentialVersion(string passwordHash) => 
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)));
}