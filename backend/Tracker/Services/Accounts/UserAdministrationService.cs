using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.DTOs;
using Tracker.Infrastructure;

namespace Tracker.Services.Accounts;

// ReSharper disable once ClassNeverInstantiated.Global
public sealed class UserAdministrationService(TrackerDbContext db, PasswordHasher<object> hasher, ProjectService projects)
{
    public async Task<List<AccountProfile>> GetAllUsersAsync(CancellationToken ct = default) =>
        await db.Users.AsNoTracking().OrderBy(u => u.NormalizedLogin)
            .Select(AccountProfile.UserProjection).ToListAsync(ct);

    public async Task<AccountProfile?> GetUserAsync(Guid userId, CancellationToken ct = default) =>
        await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(AccountProfile.UserProjection).SingleOrDefaultAsync(ct);
    
    
    public async Task<CreateUserResponse?> CreateAsync(CreateUserRequest request, UserPhoto? photo, CancellationToken ct)
    {
        var user = new User(request.Login!, request.DisplayName!);
        user.SetPassword(request.Password!, hasher);
        if (photo is not null) user.SetPhoto(photo);

        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation,
                                               ConstraintName: "users_normalized_login_key"
                                           })
        {
            return null;
        }
        
        return new CreateUserResponse(user.Id);
    }

    public async Task<bool> ResetPasswordAsync(
        Guid userId,
        ResetPasswordRequest request,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        await TransactionAdvisoryLocks.Exclusive(db, $"account:user:{userId}", ct);
        
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);
        if (user is null) return false;

        user.SetPassword(request.Password!, hasher);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return true;
    }

    public Task<UserPhoto?> GetPhotoAsync(Guid userId, AccountProfile viewer, CancellationToken ct) =>
        db.Users.AsNoTracking().Where(u => u.Id == userId).Where(UserPhoto.VisibleTo(viewer.Id, viewer.IsAdmin))
            .Select(u => u.Photo).SingleOrDefaultAsync(ct);

    public async Task<bool> SetPhotoAsync(Guid userId, UserPhoto? photo, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"account:user:{userId}", ct);
        var user = await db.Users.Include(u => u.Photo).SingleOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return false;

        user.SetPhoto(photo);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<DeactivateUserResult> DeactivateAsync(Guid userId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"account:user:{userId}", ct);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return new(false, []);
        if (!user.IsActive) return new(true, []);

        var activeMemberships = db.Memberships.Where(m => m.UserId == userId && m.IsActive);
        var projectIds = await activeMemberships.OrderBy(m => m.ProjectId).Select(m => m.ProjectId).ToListAsync(ct);
        foreach (var projectId in projectIds)
            await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);

        var memberships = await activeMemberships.OrderBy(m => m.ProjectId)
            .Select(m => new { Membership = m, m.Project.Name, m.Project.IsArchived }).ToListAsync(ct);

        List<UserTaskBlocker> blockers = [];
        foreach (var membership in memberships.Where(m => !m.IsArchived))
        {
            var member = membership.Membership;
            var tasks = await projects.GetBlockersAsync(member.ProjectId, member.Id,
                (int)(ProjectRole.Developer | ProjectRole.Tester), true, ct);
            blockers.AddRange(tasks.Select(task => new UserTaskBlocker(
                member.ProjectId, membership.Name, task.Kind, task.Id, task.Title, task.State)));
        }
        if (!user.TryDeactivate(blockers.Count > 0)) return new(true, blockers);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(true, []);
    }
}
