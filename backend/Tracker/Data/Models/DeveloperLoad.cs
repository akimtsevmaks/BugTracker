namespace Tracker.Data.Models;

internal sealed record DeveloperLoad(
    Guid MembershipId,
    Guid UserId,
    string DisplayName,
    bool HasPhoto,
    int InWork,
    int OnReview,
    int Closed,
    DateOnly? NearestDeadline);