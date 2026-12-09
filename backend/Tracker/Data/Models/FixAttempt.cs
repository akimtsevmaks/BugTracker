using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class FixAttempt
{
    private FixAttempt() { }

    internal FixAttempt(Bug bug, Membership developer, string[] links, DateTime createdAt)
    {
        Bug = bug;
        BugId = bug.Id;
        ProjectId = bug.ProjectId;
        SubmittedBy = developer;
        SubmittedById = developer.Id;
        Links = links;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid BugId { get; private set; }
    public Guid SubmittedById { get; private set; }
    public string[] Links { get; private set; } = [];
    public DateTime CreatedAt { get; private set; }
    public Review? Review { get; private set; }
    public Guid? ReviewerId { get; private set; }

    public Bug Bug { get; private set; } = null!;
    public Membership SubmittedBy { get; private set; } = null!;
    public Membership? Reviewer { get; private set; }

    public bool IsPending() => Review is null;

    internal void Close(Membership reviewer, AttemptResult result, string? reason, DateTime reviewedAt)
    {
        Reviewer = reviewer;
        ReviewerId = reviewer.Id;
        Review = new Review(this, result, reason, reviewedAt);
    }
}