using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tracker.Data;
using Tracker.Data.Enums;
using Tracker.Data.Models;
using Tracker.DTOs;
using Tracker.Infrastructure;

namespace Tracker.Services.Accounts;

public sealed class UserAdministrationService(TrackerDbContext db, TaskBlockerService taskBlockerService)
{
    public Task<List<AccountProfile>> GetUsersAsync(CancellationToken ct = default) =>
        db.Users.AsNoTracking()
            .OrderBy(u => u.NormalizedLogin)
            .Select(u => new AccountProfile(
                u.Id,
                u.Login,
                u.DisplayName,
                false,
                u.RegisteredAt,
                u.Photo == null ? null : $"/api/users/{u.Id}/photo",
                u.IsActive))
            .ToListAsync(ct);

    public Task<AccountProfile?> GetUserAsync(Guid userId, CancellationToken ct = default) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new AccountProfile(
                u.Id,
                u.Login,
                u.DisplayName,
                false,
                u.RegisteredAt,
                u.Photo == null ? null : $"/api/users/{u.Id}/photo",
                u.IsActive))
            .SingleOrDefaultAsync(ct);

    public async Task<CreateUserResponse?> CreateUserAsync(
        CreateUserRequest request,
        UserPhoto? photo,
        CancellationToken ct = default)
    {
        var user = new User(request.Login!, request.DisplayName!);
        user.SetPassword(request.Password!);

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

        user.SetPassword(request.Password!);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return true;
    }

    public Task<UserPhoto?> GetPhotoAsync(Guid userId, AccountProfile profile, CancellationToken ct = default) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == userId && u.Photo != null &&
                        (profile.IsAdmin || u.Id == profile.Id ||
                         u.Memberships.Any(m => m.IsActive && !m.Project.IsArchived &&
                                                m.Project.Memberships.Any(v => v.UserId == profile.Id && v.IsActive))))
            .Select(u => u.Photo)
            .SingleOrDefaultAsync(ct);

    public async Task<QueryResult<List<UserTaskBlocker>>> DeactivateAsync(Guid userId, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TransactionAdvisoryLocks.Exclusive(db, $"account:user:{userId}", ct);

        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct);

        if (user is null) return new QueryResult<List<UserTaskBlocker>>(Outcome.NotFound);
        if (!user.IsActive) return new QueryResult<List<UserTaskBlocker>>(Outcome.Done, []);

        var activeMemberships = db.Memberships.Where(m => m.UserId == userId && m.IsActive);

        var projectIds = await activeMemberships
            .OrderBy(m => m.ProjectId)
            .Select(m => m.ProjectId)
            .ToListAsync(ct);

        foreach (var projectId in projectIds)
            await TransactionAdvisoryLocks.Exclusive(db, $"project:{projectId}", ct);

        var memberships = await activeMemberships
            .OrderBy(m => m.ProjectId)
            .Select(m => new { Membership = m, m.Project.Name, m.Project.IsArchived })
            .ToListAsync(ct);

        List<UserTaskBlocker> blockers = [];

        foreach (var entry in memberships.Where(m => !m.IsArchived))
        {
            var member = entry.Membership;

            var tasks = await taskBlockerService.FindAsync(
                member.ProjectId, member.Id, ProjectRole.Developer | ProjectRole.Tester, true, ct);

            blockers.AddRange(tasks.Select(task =>
                new UserTaskBlocker(member.ProjectId, entry.Name, task.Kind, task.Id, task.Title, task.State)));
        }

        if (!user.TryDeactivate(blockers.Count > 0))
            return new QueryResult<List<UserTaskBlocker>>(Outcome.HasOpenTasks, blockers);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new QueryResult<List<UserTaskBlocker>>(Outcome.Done, []);
    }
}