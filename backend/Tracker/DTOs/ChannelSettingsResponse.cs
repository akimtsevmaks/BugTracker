namespace Tracker.DTOs;

public sealed record ChannelSettingsResponse(
    string Channel,
    bool Available,
    bool Enabled,
    string Destination
    );