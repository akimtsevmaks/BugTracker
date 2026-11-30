namespace Tracker.DTOs;

public sealed record ProjectDetailsResponse(
    Guid Id,
    string Name,
    string Description,
    string RepositoryUrl,
    Guid? MemberId,
    string[] Roles,
    bool IsAdmin,
    ProjectBugCounts Counts
    );

public sealed record ProjectBugCounts(
    int Waiting,
    int InWork,
    int OnReview,
    int Closed
    );