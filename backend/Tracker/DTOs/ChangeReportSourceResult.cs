namespace Tracker.DTOs;

public enum ChangeReportSourceStatus
{
    Changed,
    Unauthorized,
    Forbidden,
    NotFound,
    AlreadyExists
}

public sealed record ChangeReportSourceResult(
    ChangeReportSourceStatus Status,
    Guid? Id = null,
    string? Name = null,
    string? Key = null
);