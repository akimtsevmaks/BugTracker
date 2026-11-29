using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tracker.Data;
using Tracker.Data.Models;
using Tracker.DTOs;

namespace Tracker.Services.Accounts;

// ReSharper disable once ClassNeverInstantiated.Global
public sealed class UserAdministrationService(TrackerDbContext db, PasswordHasher<object> hasher)
{
    public async Task<List<AccountProfile>> GetAllUsersAsync(CancellationToken ct = default) =>
        await db.Users.AsNoTracking().OrderBy(u => u.NormalizedLogin)
            .Select(u => new AccountProfile(u.Id, u.Login, u.DisplayName, false)).ToListAsync(ct);
    
    
    public async Task<CreateUserResponse?> CreateAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        var user = new User
        {
            Login = request.Login!.Trim(),
            DisplayName = request.DisplayName!.Trim(),
            PasswordHash = hasher.HashPassword(null!, request.Password!)
        };
        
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
}