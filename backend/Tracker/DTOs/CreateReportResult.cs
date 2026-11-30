namespace Tracker.DTOs;

public enum CreateReportStatus
{
    Created,
    Unauthorized,
    ProjectNotFound,
    Forbidden
}

public sealed record CreateReportResult(
    CreateReportStatus Status,
    Guid? ReportId = null
    );