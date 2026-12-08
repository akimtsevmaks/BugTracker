namespace Tracker.DTOs;


public sealed record UpdateChannelSettingsRequest(
    ChannelSettingInput?[]? Channels
);


public sealed record ChannelSettingInput(
    string? Channel,
    bool? Enabled,
    string? Destination
);