namespace Tracker.DTOs;

public sealed record ChangeBugDeadlineRequest(
    string? Reason,
    int? Version
)

{
    internal bool HasDeadline { get; private set; }

    public DateOnly? Deadline
    {
        get;
        init
        {
            field = value;
            HasDeadline = true;
        }
    }
}