using Tracker.Data.Enums;

namespace Tracker.DTOs;

public sealed record ListReportsRequest(
    int? Offset,
    int? Limit,
    ReportState[]? States
    );