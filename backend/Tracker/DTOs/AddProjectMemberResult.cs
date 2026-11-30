namespace Tracker.DTOs;

public enum AddProjectMemberStatus
{
    Added,
    ProjectNotFound,
    UserNotFound,
    AlreadyActive
}


public sealed record AddProjectMemberResult(
    AddProjectMemberStatus Status,
    Guid? MemberId = null
    );