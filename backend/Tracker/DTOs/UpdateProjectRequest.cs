namespace Tracker.DTOs;

public sealed record UpdateProjectRequest(
    string? Name,
    string? Description,
    string? RepositoryUrl
    );