namespace Tracker.DTOs;

public sealed record ReceiveExternalReportRequest(
    string? ExternalId,
    string? Content
);