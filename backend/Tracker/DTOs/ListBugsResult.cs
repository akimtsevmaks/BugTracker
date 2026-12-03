namespace Tracker.DTOs;

public enum ListBugsStatus
{
    Success,
    ProjectNotFound,
    Forbidden
}

public sealed record ListBugsResult(
    ListBugsStatus Status,
    List<BugSummaryResponse>? Bugs = null
);