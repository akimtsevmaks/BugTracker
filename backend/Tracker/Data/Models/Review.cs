using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class Review
{
    private Review() { }

    private Review(FixAttempt attempt, AttemptResult result, string? reason, DateTime reviewedAt)
    {
        Attempt = attempt;
        Result = result;
        Reason = reason;
        ReviewedAt = reviewedAt;
    }

    internal FixAttempt Attempt { get; private set; } = null!;
    public Guid ReviewerId => Attempt.ReviewerId!.Value;
    public Membership Reviewer => Attempt.Reviewer!;
    public AttemptResult Result { get; private set; }
    public string? Reason { get; private set; }
    public DateTime ReviewedAt { get; private set; }

    internal static Review? Create(FixAttempt attempt, AttemptResult result, string? reason, DateTime reviewedAt)
    {
        if (result == AttemptResult.Returned && !string.IsNullOrWhiteSpace(reason))
            return new Review(attempt, result, reason.Trim(), reviewedAt);

        if (result == AttemptResult.Accepted && reason is null)
            return new Review(attempt, result, null, reviewedAt);

        return null;
    }
}