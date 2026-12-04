using Tracker.Data.Enums;

namespace Tracker.DTOs;

public sealed record CreateCommentResult(
    BugActionStatus Status,
    Guid? CommentId = null
    );