using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class HistoryEvent
{
    private HistoryEvent() { }

    internal HistoryEvent(
        Bug bug,
        Membership actor,
        Guid operationId,
        DateTime createdAt,
        HistoryProperty property,
        string? oldValue,
        string? newValue,
        string? reason = null)
    {
        Bug = bug;
        BugId = bug.Id;
        ProjectId = bug.ProjectId;
        Actor = actor;
        ActorId = actor.Id;
        OperationId = operationId;
        CreatedAt = createdAt;
        Property = property;
        OldValue = oldValue;
        NewValue = newValue;
        Reason = reason;
    }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid BugId { get; private set; }
    public Guid ActorId { get; private set; }
    public Guid OperationId { get; private set; }
    public HistoryProperty Property { get; private set; }
    public string? OldValue { get; private set; }
    public string? NewValue { get; private set; }
    public string? Reason { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public Bug Bug { get; private set; } = null!;
    public Membership Actor { get; private set; } = null!;
}