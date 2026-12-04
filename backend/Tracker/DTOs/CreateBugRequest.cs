namespace Tracker.DTOs;

public sealed record CreateBugRequest(
    string? Title,
    string? Description,
    string? ReproductionSteps,
    string? Priority,
    Guid? SourceReportId,
    string? PriorityReason
    );