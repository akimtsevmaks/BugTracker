using Tracker.Data.Enums;

namespace Tracker.DTOs;

public sealed record ReportSummaryResponse(
    Guid Id,
    string Content,
    ReportState State,
    DateTime CreatedAt,
    Guid? HandlerId,
    int Version,
    string Source,
    string? HandlerName
    );