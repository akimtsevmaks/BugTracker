using System.Linq.Expressions;
using Tracker.Data.Models;

namespace Tracker.DTOs;

public sealed record AccountProfile(
    Guid Id,
    string Login,
    string DisplayName,
    bool IsAdmin,
    DateTime RegisteredAt,
    string? PhotoUrl,
    bool IsActive)
{
    internal static readonly Expression<Func<User, AccountProfile>> UserProjection = user => new AccountProfile(
        user.Id, user.Login, user.DisplayName, false, user.RegisteredAt,
        user.Photo == null ? null : PhotoPath(user.Id), user.IsActive);

    internal static AccountProfile FromAccount(Account account, bool hasPhoto) =>
        new(account.Id, account.Login, account.DisplayName, account is AdminAccount, account.RegisteredAt,
            hasPhoto ? PhotoPath(account.Id) : null, account is not User { IsActive: false });

    internal static string PhotoPath(Guid userId) => $"/api/users/{userId}/photo";
}