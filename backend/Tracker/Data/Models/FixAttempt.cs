using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class FixAttempt
{
    private FixAttempt() { }

    internal FixAttempt(Bug bug, Membership developer, string[] links, DateTime submittedAt)
    {
        Bug = bug;
        BugId = bug.Id;
        ProjectId = bug.ProjectId;
        SubmittedBy = developer;
        SubmittedById = developer.Id;
        Links = links;
        CreatedAt = submittedAt;
    }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid BugId { get; private set; }
    public Guid SubmittedById { get; private set; }
    private string[] _links = [];
    public string[] Links
    {
        get => (string[])_links.Clone();
        private set => _links = value;
    }
    public DateTime CreatedAt { get; private set; }
    public Review? Review { get; private set; }
    internal Guid? ReviewerId { get; private set; }
    internal Membership? Reviewer { get; private set; }

    public Bug Bug { get; private set; } = null!;
    public Membership SubmittedBy { get; private set; } = null!;

    public bool IsPending() => Review is null;

    internal BugActionStatus Finish(AttemptResult result, Membership reviewer, string? returnReason, DateTime now)
    {
        if (reviewer.ProjectId != ProjectId || !reviewer.HasRole(ProjectRole.Tester))
            return BugActionStatus.Forbidden;
        if (!IsPending() || now < CreatedAt)
            return BugActionStatus.Conflict;

        var review = Models.Review.Create(this, result, returnReason, now);
        if (review is null)
            return BugActionStatus.Conflict;

        Reviewer = reviewer;
        ReviewerId = reviewer.Id;
        Review = review;
        return BugActionStatus.Succeeded;
    }
}