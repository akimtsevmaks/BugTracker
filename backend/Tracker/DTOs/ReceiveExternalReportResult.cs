namespace Tracker.DTOs;


public enum ReceiveExternalReportStatus
{
    Received,
    Unauthorized,
    Conflict
}


public sealed record ReceiveExternalReportResult(
    ReceiveExternalReportStatus Status,
    Guid? ReportId = null
);

public sealed record ReceiveExternalReportResponse(
    Guid Id
);