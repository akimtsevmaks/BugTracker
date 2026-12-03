using Tracker.Data.Enums;

namespace Tracker.DTOs;

public sealed record BugSummaryResponse(
    Guid Id,
    string Title,
    BugPriority Priority,
    BugState State,
    Guid? AssigneeId,
    string? AssigneeName,
    DateOnly? Deadline,
    DateTime CreatedAt,
    int Version
);