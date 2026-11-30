namespace Tracker.DTOs;

public sealed record ChangePasswordRequest(
    string? CurrentPassword,
    string? NewPassword
    );