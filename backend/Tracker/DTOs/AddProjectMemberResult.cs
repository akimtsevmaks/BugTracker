using Tracker.Data.Enums;

namespace Tracker.DTOs;

public sealed record AddProjectMemberResult(
    AddProjectMemberStatus Status,
    Guid? MemberId = null
    );