namespace Tracker.DTOs;

public sealed record CreateProjectRequest(
    string? Name,
    string? Description,
    string? RepositoryUrl
    );