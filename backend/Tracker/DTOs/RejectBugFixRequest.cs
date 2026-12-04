namespace Tracker.DTOs;

public sealed record RejectBugFixRequest(
    string? Reason,
    int? Version
);