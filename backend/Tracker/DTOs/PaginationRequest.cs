namespace Tracker.DTOs;

public sealed record PaginationRequest(
    int? Offset, 
    int? Limit
    );