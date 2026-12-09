using Microsoft.EntityFrameworkCore;
using Tracker.Data;
using Tracker.Data.Models;
using Tracker.Infrastructure;

namespace Tracker.Services.Accounts;

public static class AdminInitialization
{
    public static async Task<bool> CreateIfMissingAsync(
        TrackerDbContext db,
        string? initialPassword,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SET LOCAL ROLE bugtracker_owner", ct);
        await TransactionAdvisoryLocks.Exclusive(db, "initialization:admin", ct);

        var isAdminExists = await db.Administrators.AnyAsync(ct);

        if (isAdminExists)
        {
            await transaction.CommitAsync(ct);
            return false;
        }

        if (initialPassword is not { Length: >= 8 and <= 128 } || string.IsNullOrWhiteSpace(initialPassword))
            throw new InvalidOperationException("пароль админа 8-128 символов, не может состоять только из пробельных символов");

        var admin = new Administrator("admin", "Администратор");
        admin.SetPassword(initialPassword);

        db.Administrators.Add(admin);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return true;
    }
}