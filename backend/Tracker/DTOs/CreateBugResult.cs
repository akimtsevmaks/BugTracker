using Tracker.Data.Enums;

namespace Tracker.DTOs;

public sealed record CreateBugResult(
    BugActionStatus Status,
    Guid? BugId = null
    );