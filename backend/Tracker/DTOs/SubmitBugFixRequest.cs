namespace Tracker.DTOs;

public sealed record SubmitBugFixRequest(
    string[]? Links,
    int? Version
);