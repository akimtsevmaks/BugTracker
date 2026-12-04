namespace Tracker.DTOs;

public sealed record AcceptBugFixRequest(
    string? ReleaseUrl,
    int? Version
);