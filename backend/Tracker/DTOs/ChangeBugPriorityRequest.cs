namespace Tracker.DTOs;

public sealed record ChangeBugPriorityRequest(
    string? Priority,
    string? Reason,
    int? Version
);