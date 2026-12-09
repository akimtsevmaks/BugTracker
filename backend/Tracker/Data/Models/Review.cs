using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class Review
{
    private Review() { }

    internal Review(FixAttempt attempt, AttemptResult result, string? reason, DateTime reviewedAt)
    {
        Attempt = attempt;
        Result = result;
        Reason = reason;
        ReviewedAt = reviewedAt;
    }

    internal FixAttempt Attempt { get; private set; } = null!;
    public AttemptResult Result { get; private set; }
    public string? Reason { get; private set; }
    public DateTime ReviewedAt { get; private set; }
}