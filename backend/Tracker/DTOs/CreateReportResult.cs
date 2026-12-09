using Tracker.Data.Enums;

namespace Tracker.DTOs;

public sealed record CreateReportResult(
    CreateReportStatus Status,
    Guid? ReportId = null
    );