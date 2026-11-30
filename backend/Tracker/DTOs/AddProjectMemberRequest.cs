namespace Tracker.DTOs;

public sealed record AddProjectMemberRequest(
    Guid? UserId,
    string[]? Roles
    );