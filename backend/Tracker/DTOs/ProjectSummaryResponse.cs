namespace Tracker.DTOs;

public sealed record ProjectSummaryResponse(
    Guid Id,
    string Name,
    string Description,
    string RepositoryUrl
    );