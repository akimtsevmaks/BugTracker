namespace Tracker.DTOs;

public sealed record CreateUserRequest(
    string? Login,
    string? DisplayName,
    string? Password
    );