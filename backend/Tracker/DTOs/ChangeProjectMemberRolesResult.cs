using Tracker.Data.Enums;

namespace Tracker.DTOs;

public sealed record ProjectMemberTaskBlocker(
    string Kind,
    Guid Id,
    string Title,
    string State
    );


public sealed record ChangeProjectMemberRolesResult(
    ChangeProjectMemberRolesStatus Status,
    List<ProjectMemberTaskBlocker>? Blockers = null
    );