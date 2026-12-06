using System.Text.Json.Serialization;

namespace Tracker.DTOs;

public sealed record CreateReportRequest(
    string? Content,
    string? ReproductionSteps)
{
    [JsonIgnore]
    public List<UploadedFile> Files { get; } = [];
}