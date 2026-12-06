using System.Text.Json.Serialization;

namespace Tracker.DTOs;

public sealed record CreateBugRequest(
    string? Title,
    string? Description,
    string? ReproductionSteps,
    string? Priority,
    Guid? SourceReportId,
    string? PriorityReason)
{
    [JsonIgnore]
    public List<UploadedFile> Files { get; } = [];
}