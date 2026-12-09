namespace Tracker.DTOs;

public sealed record ProjectMemberTaskBlocker(
    string Kind,
    Guid Id,
    string Title,
    string State
    );