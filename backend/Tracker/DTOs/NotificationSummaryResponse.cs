namespace Tracker.DTOs;

public sealed record NotificationSummaryResponse(
    Guid Id,
    Guid ProjectId,
    Guid BugId,
    string Text,
    DateTime CreatedAt,
    bool IsRead
);