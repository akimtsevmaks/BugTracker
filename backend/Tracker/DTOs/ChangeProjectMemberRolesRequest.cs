namespace Tracker.DTOs;

public sealed record ChangeProjectMemberRolesRequest(
    string[]? Roles,
    bool ShowAllBlockers = false
    );