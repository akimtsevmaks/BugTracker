namespace Tracker.DTOs;

public sealed record AssignBugRequest(
    Guid? MemberId,
    int? Version 
    );