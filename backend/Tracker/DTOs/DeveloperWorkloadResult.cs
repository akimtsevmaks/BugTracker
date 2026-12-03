namespace Tracker.DTOs;

public enum DeveloperWorkloadStatus
{
    Success,
    ProjectNotFound,
    Forbidden
}

public sealed record DeveloperWorkloadResult(
    DeveloperWorkloadStatus Status,
    List<DeveloperWorkloadResponse>? Developers = null
    );