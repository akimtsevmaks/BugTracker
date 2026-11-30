namespace Tracker.DTOs;

public sealed record CreateReportRequest(
    string? Content,
    string? ReproductionSteps
    );