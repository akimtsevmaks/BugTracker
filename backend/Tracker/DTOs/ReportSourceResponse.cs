namespace Tracker.DTOs;

public sealed record ReportSourceResponse(
    Guid Id,
    string Name
);

public sealed record ReportSourceKeyResponse(
    Guid Id,
    string Name,
    string Key
);