using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class Report
{
    private Report() { }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid SenderId { get; private set; }
    public string Content { get; private set; } = null!;
    public string ReproductionSteps { get; private set; } = null!;
    public ReportState State { get; private set; }
    public Guid? HandlerId { get; private set; }
    public string? Explanation { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public int Version { get; private set; }

    private readonly List<Attachment> _attachments = [];
    public IReadOnlyCollection<Attachment> Attachments => _attachments;
    public Bug? CreatedBug { get; private set; }
    public Membership? Handler { get; private set; }
    public Membership Sender { get; private set; } = null!;
    public Project Project { get; private set; } = null!;

    public static CreateReportStatus Submit(Project project, Membership sender, string? content, string? reproductionSteps,
        IEnumerable<Attachment> attachments, out Report? report)
    {
        report = null;
        if (project.IsArchived || project.Id != sender.ProjectId || !sender.IsActive)
            return CreateReportStatus.ProjectNotFound;
        if (!sender.HasRole(ProjectRole.Developer)) return CreateReportStatus.Forbidden;
        if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(reproductionSteps))
            return CreateReportStatus.InvalidInput;

        report = new Report
        {
            Project = project,
            ProjectId = project.Id,
            Sender = sender,
            SenderId = sender.Id,
            Content = content.Trim(),
            ReproductionSteps = reproductionSteps.Trim(),
            State = ReportState.NotProcessed,
            Version = 1,
            CreatedAt = DateTime.UtcNow
        };
        report._attachments.AddRange(attachments);
        return CreateReportStatus.Created;
    }

    public ReportActionStatus Take(Membership tester, int? version)
    {
        var access = CanTake(tester, version);
        if (access != ReportActionStatus.Succeeded) return access;

        Handler = tester;
        HandlerId = tester.Id;
        State = ReportState.InProcessing;
        Version++;
        return ReportActionStatus.Succeeded;
    }

    public ReportActionStatus Complete(Membership tester, string? explanation, int? version)
    {
        var access = CanComplete(tester, version);
        if (access != ReportActionStatus.Succeeded) return access;

        State = ReportState.Processed;
        Explanation = string.IsNullOrWhiteSpace(explanation) ? null : explanation.Trim();
        Version++;
        return ReportActionStatus.Succeeded;
    }

    internal ReportActionStatus CanTake(Membership tester, int? version = null) =>
        CheckProcessingStep(tester, ReportState.NotProcessed, version);

    internal ReportActionStatus CanComplete(Membership tester, int? version = null) =>
        CheckProcessingStep(tester, ReportState.InProcessing, version);

    private ReportActionStatus CheckProcessingStep(Membership tester, ReportState requiredState, int? version)
    {
        if (tester.ProjectId != ProjectId || Project.IsArchived || !tester.IsActive) return ReportActionStatus.NotFound;
        if (!tester.HasRole(ProjectRole.Tester)) return ReportActionStatus.Forbidden;
        if (State != requiredState || (version.HasValue && version != Version)) return ReportActionStatus.Conflict;
        if (requiredState == ReportState.InProcessing && HandlerId != tester.Id) return ReportActionStatus.Conflict;
        return ReportActionStatus.Succeeded;
    }

    public BugActionStatus EnsureCanCreateBug(Membership author) => CanCreateBug(author, CreatedBug is not null);

    internal BugActionStatus CanCreateBug(Membership author, bool hasBug) => CanComplete(author) switch
    {
        ReportActionStatus.NotFound => BugActionStatus.NotFound,
        ReportActionStatus.Forbidden => BugActionStatus.Forbidden,
        ReportActionStatus.Succeeded when !hasBug => BugActionStatus.Succeeded,
        _ => BugActionStatus.Conflict
    };

    internal void RegisterBug(Bug bug)
    {
        CreatedBug = bug;
        Version++;
    }
}