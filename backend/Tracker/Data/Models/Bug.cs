using System.Globalization;
using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class Bug
{
    private readonly List<Attachment> _attachments = [];
    private readonly List<FixAttempt> _attempts = [];
    private readonly List<Comment> _comments = [];
    private readonly List<HistoryEvent> _histories = [];

    private Bug() { }

    internal Bug(
        Project project,
        Membership author,
        string title,
        string description,
        string reproductionSteps,
        BugPriority priority,
        Report? sourceReport,
        IEnumerable<Attachment> attachments,
        string? priorityReason)
    {
        Project = project;
        ProjectId = project.Id;
        Author = author;
        AuthorId = author.Id;
        SourceReport = sourceReport;
        SourceReportId = sourceReport?.Id;
        Title = title.Trim();
        Description = description.Trim();
        ReproductionSteps = reproductionSteps.Trim();
        Priority = priority;
        State = BugState.Waiting;
        Version = 1;
        CreatedAt = DateTime.UtcNow;
        _attachments.AddRange(attachments);

        var operationId = Guid.NewGuid();

        _histories.Add(new HistoryEvent(this, author, operationId, CreatedAt, HistoryProperty.State,
            null, State.ToString()));

        if (!string.IsNullOrWhiteSpace(priorityReason))
            _histories.Add(new HistoryEvent(this, author, operationId, CreatedAt, HistoryProperty.Priority,
                null, Priority.ToString(), priorityReason.Trim()));
    }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid AuthorId { get; private set; }
    public Guid? SourceReportId { get; private set; }
    public Guid? AssigneeId { get; private set; }
    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public string ReproductionSteps { get; private set; } = null!;
    public BugPriority Priority { get; private set; }
    public BugState State { get; private set; }
    public DateOnly? Deadline { get; private set; }
    public string? ReleaseUrl { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public int Version { get; private set; }

    public IReadOnlyCollection<Attachment> Attachments => _attachments;
    public IReadOnlyCollection<FixAttempt> Attempts => _attempts;
    public IReadOnlyCollection<Comment> Comments => _comments;
    public IReadOnlyCollection<HistoryEvent> Histories => _histories;
    public ICollection<Notification> Notifications { get; } = [];

    public Project Project { get; private set; } = null!;
    public Membership Author { get; private set; } = null!;
    public Membership? Assignee { get; private set; }
    public Report? SourceReport { get; private set; }

    public bool CanDo(BugAction action, bool? hasPendingAttempt = null)
    {
        var pending = hasPendingAttempt ?? _attempts.Any(a => a.IsPending());

        return action switch
        {
            BugAction.Take or BugAction.Assign => State == BugState.Waiting && AssigneeId is null,
            BugAction.Reassign => State == BugState.InWork,
            BugAction.Submit => State == BugState.InWork && !pending,
            BugAction.Accept or BugAction.Reject => State == BugState.OnReview && pending,
            BugAction.Comment or BugAction.Pin or BugAction.Priority or BugAction.Deadline => State != BugState.Closed,
            _ => false
        };
    }

    public Outcome Take(Membership developer)
    {
        if (!CanDo(BugAction.Take)) return Outcome.Conflict;

        return SetAssignee(developer, developer);
    }

    public Outcome Assign(Membership teamLead, Membership? developer)
    {
        if (!CanDo(BugAction.Assign)) return Outcome.Conflict;

        return SetAssignee(teamLead, developer);
    }

    public Outcome Reassign(Membership teamLead, Membership? developer)
    {
        if (!CanDo(BugAction.Reassign)) return Outcome.Conflict;

        return SetAssignee(teamLead, developer);
    }

    public Outcome ChangeDeadline(Membership teamLead, DateOnly? deadline, string? reason)
    {
        if (!CanDo(BugAction.Deadline)) return Outcome.Conflict;
        if (deadline == Deadline || string.IsNullOrWhiteSpace(reason)) return Outcome.InvalidData;

        _histories.Add(new HistoryEvent(this, teamLead, Guid.NewGuid(), DateTime.UtcNow, HistoryProperty.Deadline,
            FormatDate(Deadline), FormatDate(deadline), reason.Trim()));

        Deadline = deadline;
        Version++;

        return Outcome.Done;
    }

    public Outcome ChangePriority(Membership teamLead, BugPriority priority, string? reason)
    {
        if (!CanDo(BugAction.Priority)) return Outcome.Conflict;
        if (priority == Priority || !Enum.IsDefined(priority) || string.IsNullOrWhiteSpace(reason))
            return Outcome.InvalidData;

        _histories.Add(new HistoryEvent(this, teamLead, Guid.NewGuid(), DateTime.UtcNow, HistoryProperty.Priority,
            Priority.ToString(), priority.ToString(), reason.Trim()));

        Priority = priority;
        Version++;

        return Outcome.Done;
    }

    public Outcome SubmitFix(Membership developer, IEnumerable<string> links, out FixAttempt? attempt)
    {
        attempt = null;

        if (!CanDo(BugAction.Submit)) return Outcome.Conflict;

        var addresses = links.Select(link => link.Trim()).ToArray();

        if (addresses.Length is < 1 or > 20 || addresses.Any(link => !WebAddress.IsValid(link)))
            return Outcome.InvalidData;

        var now = DateTime.UtcNow;

        attempt = new FixAttempt(this, developer, addresses.Distinct(StringComparer.Ordinal).ToArray(), now);
        _attempts.Add(attempt);

        ChangeState(BugState.OnReview, developer, Guid.NewGuid(), now);
        Version++;

        return Outcome.Done;
    }

    public Outcome RejectFix(Membership tester, string? reason)
    {
        if (!CanDo(BugAction.Reject)) return Outcome.Conflict;

        var attempt = _attempts.Single(a => a.IsPending());
        var now = DateTime.UtcNow;

        if (now < attempt.CreatedAt) return Outcome.Conflict;
        if (string.IsNullOrWhiteSpace(reason)) return Outcome.InvalidData;

        attempt.Close(tester, AttemptResult.Returned, reason.Trim(), now);
        ChangeState(BugState.InWork, tester, Guid.NewGuid(), now, reason.Trim());
        Version++;

        return Outcome.Done;
    }

    public Outcome AcceptFix(Membership tester, string? releaseUrl)
    {
        if (!CanDo(BugAction.Accept)) return Outcome.Conflict;
        if (!WebAddress.IsValid(releaseUrl?.Trim())) return Outcome.InvalidData;

        var attempt = _attempts.Single(a => a.IsPending());
        var now = DateTime.UtcNow;

        if (now < attempt.CreatedAt) return Outcome.Conflict;

        var operationId = Guid.NewGuid();

        attempt.Close(tester, AttemptResult.Accepted, null, now);

        _histories.Add(new HistoryEvent(this, tester, operationId, now, HistoryProperty.ReleaseUrl,
            ReleaseUrl, releaseUrl!.Trim()));

        ReleaseUrl = releaseUrl.Trim();
        ChangeState(BugState.Closed, tester, operationId, now);
        Version++;

        return Outcome.Done;
    }

    public Outcome AddComment(
        Membership author,
        string? text,
        IEnumerable<Attachment> attachments,
        out Comment? comment)
    {
        comment = null;

        if (!CanDo(BugAction.Comment)) return Outcome.Conflict;
        if (string.IsNullOrWhiteSpace(text)) return Outcome.InvalidData;

        comment = new Comment(this, author, text, attachments);
        _comments.Add(comment);

        return Outcome.Done;
    }

    private Outcome SetAssignee(Membership actor, Membership? developer)
    {
        if (developer is null || developer.ProjectId != ProjectId || !developer.HasRole(ProjectRole.Developer))
            return Outcome.InvalidAssignee;

        if (AssigneeId == developer.Id) return Outcome.Conflict;

        var operationId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        _histories.Add(new HistoryEvent(this, actor, operationId, now, HistoryProperty.Assignee,
            AssigneeId?.ToString(), developer.Id.ToString()));

        Assignee = developer;
        AssigneeId = developer.Id;

        if (State == BugState.Waiting) ChangeState(BugState.InWork, actor, operationId, now);

        Version++;

        return Outcome.Done;
    }

    private void ChangeState(BugState state, Membership actor, Guid operationId, DateTime now, string? reason = null)
    {
        _histories.Add(new HistoryEvent(this, actor, operationId, now, HistoryProperty.State,
            State.ToString(), state.ToString(), reason));

        State = state;
    }

    private static string? FormatDate(DateOnly? date) =>
        date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}