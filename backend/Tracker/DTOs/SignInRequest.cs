namespace Tracker.DTOs;

public sealed record SignInRequest(
    string? Login,
    string? Password
    );