using System.Globalization;
using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class Bug
{
    private Bug() { }

    internal Bug(Project project, Membership author, string title, string description, string reproductionSteps,
        BugPriority priority, Report? sourceReport, IEnumerable<Attachment> attachments, string? priorityReason)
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

        var operation = Guid.NewGuid();
        _histories.Add(new HistoryEvent(this, author, operation, CreatedAt, HistoryProperty.State, null, State.ToString()));
        if (!string.IsNullOrWhiteSpace(priorityReason))
            _histories.Add(new HistoryEvent(this, author, operation, CreatedAt, HistoryProperty.Priority,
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

    private readonly List<Attachment> _attachments = [];
    private readonly List<FixAttempt> _attempts = [];
    private readonly List<Comment> _comments = [];
    private readonly List<HistoryEvent> _histories = [];
    public IReadOnlyCollection<Attachment> Attachments => _attachments;
    public IReadOnlyCollection<FixAttempt> Attempts => _attempts;
    public IReadOnlyCollection<Comment> Comments => _comments;
    public IReadOnlyCollection<HistoryEvent> Histories => _histories;
    public Membership? Assignee { get; private set; }
    public Membership Author { get; private set; } = null!;
    public ICollection<Notification> Notifications { get; private set; } = [];
    public Project Project { get; private set; } = null!;
    public Report? SourceReport { get; private set; }

    internal BugActionStatus CheckAction(BugAction action, Membership? actor, bool? hasPendingAttempt = null)
    {
        if (Project is { IsArchived: true }) return BugActionStatus.NotFound;
        if (actor is null || !actor.IsActive || actor.ProjectId != ProjectId)
            return BugActionStatus.Forbidden;

        var requiredRole = action switch
        {
            BugAction.Take or BugAction.Submit => ProjectRole.Developer,
            BugAction.Assign or BugAction.Reassign or BugAction.Priority or BugAction.Deadline => ProjectRole.TeamLead,
            BugAction.Reject or BugAction.Accept => ProjectRole.Tester,
            _ => (ProjectRole)0
        };
        if ((requiredRole != 0 && !actor.HasRole(requiredRole)) || (action == BugAction.Submit && AssigneeId != actor.Id))
            return BugActionStatus.Forbidden;

        bool HasPendingAttempt() => hasPendingAttempt ?? _attempts.Any(a => a.IsPending());
        var allowed = action switch
        {
            BugAction.Take or BugAction.Assign => State == BugState.Waiting && AssigneeId is null,
            BugAction.Reassign => State == BugState.InWork,
            BugAction.Submit => State == BugState.InWork && !HasPendingAttempt(),
            BugAction.Accept or BugAction.Reject => State == BugState.OnReview && HasPendingAttempt(),
            BugAction.Comment or BugAction.Pin or BugAction.Priority or BugAction.Deadline => State != BugState.Closed,
            _ => false
        };
        return allowed ? BugActionStatus.Succeeded : BugActionStatus.Conflict;
    }

    public BugActionStatus Take(Membership developer) => SetAssignee(BugAction.Take, developer, developer);
    public BugActionStatus Assign(Membership teamLead, Membership? developer) => SetAssignee(BugAction.Assign, teamLead, developer);
    public BugActionStatus Reassign(Membership teamLead, Membership? developer) => SetAssignee(BugAction.Reassign, teamLead, developer);

    private BugActionStatus SetAssignee(BugAction action, Membership actor, Membership? developer)
    {
        var access = CheckAction(action, actor);
        if (access != BugActionStatus.Succeeded) return access;
        if (developer is null || developer.ProjectId != ProjectId || !developer.HasRole(ProjectRole.Developer))
            return BugActionStatus.InvalidAssignee;
        if (AssigneeId == developer.Id) return BugActionStatus.Conflict;

        var operation = Guid.NewGuid();
        var now = DateTime.UtcNow;
        _histories.Add(new HistoryEvent(this, actor, operation, now, HistoryProperty.Assignee,
            AssigneeId?.ToString(), developer.Id.ToString()));
        Assignee = developer;
        AssigneeId = developer.Id;
        if (State == BugState.Waiting) ChangeState(BugState.InWork, actor, operation, now);
        Version++;
        return BugActionStatus.Succeeded;
    }

    public BugActionStatus SetDeadline(Membership teamLead, DateOnly? deadline, string? reason)
    {
        var access = CheckAction(BugAction.Deadline, teamLead);
        if (access != BugActionStatus.Succeeded) return access;
        if (deadline == Deadline || string.IsNullOrWhiteSpace(reason)) return BugActionStatus.Conflict;

        _histories.Add(new HistoryEvent(this, teamLead, Guid.NewGuid(), DateTime.UtcNow, HistoryProperty.Deadline,
            Deadline?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            deadline?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), reason.Trim()));
        Deadline = deadline;
        Version++;
        return BugActionStatus.Succeeded;
    }

    public BugActionStatus ChangePriority(Membership teamLead, BugPriority priority, string? reason)
    {
        var access = CheckAction(BugAction.Priority, teamLead);
        if (access != BugActionStatus.Succeeded) return access;
        if (priority == Priority || !Enum.IsDefined(priority) || string.IsNullOrWhiteSpace(reason))
            return BugActionStatus.Conflict;

        _histories.Add(new HistoryEvent(this, teamLead, Guid.NewGuid(), DateTime.UtcNow, HistoryProperty.Priority,
            Priority.ToString(), priority.ToString(), reason.Trim()));
        Priority = priority;
        Version++;
        return BugActionStatus.Succeeded;
    }

    public BugActionStatus SubmitFix(Membership developer, IEnumerable<string> links, out FixAttempt? attempt)
    {
        attempt = null;
        var access = CheckAction(BugAction.Submit, developer);
        if (access != BugActionStatus.Succeeded) return access;

        var addresses = links.Select(link => link.Trim()).ToArray();
        if (addresses.Length is < 1 or > 20 || addresses.Any(link => !IsWebAddress(link)))
            return BugActionStatus.Conflict;

        var now = DateTime.UtcNow;
        attempt = new FixAttempt(this, developer, addresses.Distinct(StringComparer.Ordinal).ToArray(), now);
        _attempts.Add(attempt);
        ChangeState(BugState.OnReview, developer, Guid.NewGuid(), now);
        Version++;
        return BugActionStatus.Succeeded;
    }

    public BugActionStatus RejectFix(Membership tester, string? reason) => ReviewFix(tester, AttemptResult.Returned, reason);
    public BugActionStatus AcceptFix(Membership tester, string? releaseUrl) => ReviewFix(tester, AttemptResult.Accepted, releaseUrl);

    private BugActionStatus ReviewFix(Membership tester, AttemptResult result, string? value)
    {
        var accepted = result == AttemptResult.Accepted;
        var access = CheckAction(accepted ? BugAction.Accept : BugAction.Reject, tester);
        if (access != BugActionStatus.Succeeded) return access;
        if (accepted && !IsWebAddress(value?.Trim())) return BugActionStatus.Conflict;

        var attempt = _attempts.Single(a => a.IsPending());
        var now = DateTime.UtcNow;
        var status = attempt.Finish(result, tester, accepted ? null : value, now);
        if (status != BugActionStatus.Succeeded) return status;

        var operation = Guid.NewGuid();
        if (accepted)
        {
            _histories.Add(new HistoryEvent(this, tester, operation, now, HistoryProperty.ReleaseUrl, ReleaseUrl, value!.Trim()));
            ReleaseUrl = value.Trim();
        }
        ChangeState(accepted ? BugState.Closed : BugState.InWork, tester, operation, now, attempt.Review!.Reason);
        Version++;
        return BugActionStatus.Succeeded;
    }

    public BugActionStatus AddComment(Membership author, string? text, IEnumerable<Attachment> attachments, out Comment? comment)
    {
        comment = null;
        var access = CheckAction(BugAction.Comment, author);
        if (access != BugActionStatus.Succeeded) return access;
        if (string.IsNullOrWhiteSpace(text)) return BugActionStatus.Conflict;

        comment = new Comment(this, author, text, attachments);
        _comments.Add(comment);
        return BugActionStatus.Succeeded;
    }

    private void ChangeState(BugState next, Membership actor, Guid operation, DateTime now, string? reason = null)
    {
        _histories.Add(new HistoryEvent(this, actor, operation, now, HistoryProperty.State, State.ToString(), next.ToString(), reason));
        State = next;
    }

    private static bool IsWebAddress(string? link) =>
        Uri.TryCreate(link, UriKind.Absolute, out var address) &&
        (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps);
}