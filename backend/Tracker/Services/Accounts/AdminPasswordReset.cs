using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Infrastructure;

namespace Tracker.Services.Accounts;

public static class AdminPasswordReset
{
    public static async Task ResetPasswordAsync(
        TrackerDbContext db,
        PasswordHasher<object> hasher,
        string? newPassword,
        CancellationToken ct = default)
    {
        if (newPassword is not { Length: >= 8 and <= 128 } || string.IsNullOrWhiteSpace(newPassword))
        {
            throw new InvalidOperationException("пароль админа 8-128 символов, не может состоять только из пробельных символов");
        }
        
        
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SET LOCAL ROLE bugtracker_owner", ct);
        await TransactionAdvisoryLocks.Exclusive(db, "initialization:admin", ct);
        
        var admin = await db.AdminAccounts.SingleOrDefaultAsync(ct);

        if (admin is null)
            throw new InvalidOperationException("админ не создан");
        
        await TransactionAdvisoryLocks.Exclusive(db, $"account:admin:{admin.Id}", ct);
        
        admin.PasswordHash = hasher.HashPassword(null!, newPassword);
        
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}