namespace Tracker.DTOs;

public sealed record AuthenticatedSession(
    AccountProfile Profile,
    string CredentialVersion
    );