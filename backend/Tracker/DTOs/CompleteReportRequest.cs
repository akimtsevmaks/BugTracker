namespace Tracker.DTOs;

public sealed record CompleteReportRequest(
    string? Explanation,
    int? Version
    );