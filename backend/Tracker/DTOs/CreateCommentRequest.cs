using System.Text.Json.Serialization;

namespace Tracker.DTOs;

public sealed record CreateCommentRequest(
    string? Text
)
{
    [JsonIgnore]
    public List<UploadedFile> Files { get; } = [];
}