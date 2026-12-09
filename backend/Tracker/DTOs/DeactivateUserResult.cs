namespace Tracker.DTOs;

public sealed record UserTaskBlocker(Guid ProjectId, string ProjectName, string Kind, Guid Id, string Title, string State);

public sealed record DeactivateUserResult(bool Found, IReadOnlyList<UserTaskBlocker> Blockers);