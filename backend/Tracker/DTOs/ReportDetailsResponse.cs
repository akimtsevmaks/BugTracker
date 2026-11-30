using Tracker.Data.Enums;

namespace Tracker.DTOs;

public sealed record ReportDetailsResponse(
    Guid Id,
    string Content,
    string? ReproductionSteps,
    ReportState State,
    DateTime CreatedAt,
    Guid? HandlerId,
    string? Explanation,
    int Version,
    Guid? BugId,
    string Source,
    string? HandlerName,
    List<ReportAttachmentResponse> Attachments,
    List<string> Actions
    );
    

public sealed record ReportAttachmentResponse(
    Guid Id,
    string FileName
    );