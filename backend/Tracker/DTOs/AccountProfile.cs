namespace Tracker.DTOs;

public sealed record AccountProfile(
    Guid Id,
    string Login,
    string DisplayName,
    bool IsAdmin,
    DateTime RegisteredAt,
    string? PhotoUrl,
    bool IsActive
    );