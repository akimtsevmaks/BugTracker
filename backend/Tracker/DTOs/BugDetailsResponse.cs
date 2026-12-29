using Tracker.Data.Enums;

namespace Tracker.DTOs;


public sealed record BugDetailsResponse(
    Guid Id,
    string Title,
    string Description,
    string ReproductionSteps,
    BugPriority Priority,
    BugState State,
    DateOnly? Deadline,
    Guid AuthorId,
    string AuthorName,
    Guid? AssigneeId,
    string? AssigneeName,
    Guid? SourceReportId,
    string? ReleaseUrl,
    DateTime CreatedAt,
    int Version,
    List<string> Actions,
    List<BugAttachmentResponse> Attachments,
    List<BugHistoryResponse> History,
    List<BugAttemptResponse> Attempts,
    List<BugCommentResponse> Comments
);


public sealed record BugAttachmentResponse(
    Guid Id,
    string FileName
);


public sealed record BugHistoryResponse(
    Guid Id,
    Guid OperationId,
    HistoryProperty Property,
    string? OldValue,
    string? NewValue,
    string? Reason,
    DateTime CreatedAt,
    string ActorName,
    string? AssigneeName
);


public sealed record BugAttemptResponse(
    Guid Id,
    string[] Links,
    AttemptResult? Result,
    string? Reason,
    DateTime CreatedAt,
    DateTime? ReviewedAt,
    string SubmittedByName,
    string? ReviewerName
);


public sealed record BugCommentResponse(
    Guid Id,
    string Text,
    bool IsPinned,
    DateTime CreatedAt,
    string AuthorName,
    List<BugAttachmentResponse> Attachments
);