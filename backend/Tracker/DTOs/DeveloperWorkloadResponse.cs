namespace Tracker.DTOs;

public sealed record DeveloperWorkloadResponse(
    Guid MemberId,
    string DisplayName,
    int InWork,
    int OnReview,
    int Closed,
    DateOnly? NearestDeadline,
    Guid UserId,
    string? PhotoUrl
    );