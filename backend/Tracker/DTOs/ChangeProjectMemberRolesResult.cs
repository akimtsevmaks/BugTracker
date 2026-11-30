namespace Tracker.DTOs;

public enum ChangeProjectMemberRolesStatus
{
    Changed,
    MemberNotFound,
    OutstandingTasks
}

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