namespace Tracker.DTOs;

public sealed record ProjectMemberResponse(
    Guid Id,
    Guid UserId,
    string Login,
    string DisplayName,
    bool IsActive,
    string[] Roles,
    string? PhotoUrl
    );