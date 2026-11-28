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
        var credentialVersion = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(admin.PasswordHash)));
        
        return new AuthenticatedSession(profile, credentialVersion);
    }
}