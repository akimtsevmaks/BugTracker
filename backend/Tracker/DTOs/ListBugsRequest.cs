using Tracker.Data.Enums;

namespace Tracker.DTOs;

public sealed record ListBugsRequest(
    int? Offset,
    int? Limit,
    BugState[]? States,
    BugPriority[]? Priorities,
    Guid? AssigneeId,
    bool? Mine,
    BugState? FirstState = null
);