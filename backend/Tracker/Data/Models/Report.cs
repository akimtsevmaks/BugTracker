using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class Report
{
    private readonly List<Attachment> _attachments = [];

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

    public IReadOnlyCollection<Attachment> Attachments => _attachments;
    public Bug? CreatedBug { get; private set; }
    public Membership? Handler { get; private set; }
    public Membership Sender { get; private set; } = null!;
    public Project Project { get; private set; } = null!;

    public static Outcome Submit(
        Project project,
        Membership sender,
        string? content,
        string? reproductionSteps,
        IEnumerable<Attachment> attachments,
        out Report? report)
    {
        report = null;

        if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(reproductionSteps))
            return Outcome.InvalidData;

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

        return Outcome.Done;
    }

    public Outcome Take(Membership tester, int? version)
    {
        if (!CanTake(version)) return Outcome.Conflict;

        Handler = tester;
        HandlerId = tester.Id;
        State = ReportState.InProcessing;
        Version++;

        return Outcome.Done;
    }

    public Outcome Complete(Membership tester, string? explanation, int? version)
    {
        if (!CanComplete(tester, version)) return Outcome.Conflict;

        State = ReportState.Processed;
        Explanation = string.IsNullOrWhiteSpace(explanation) ? null : explanation.Trim();
        Version++;

        return Outcome.Done;
    }

    public bool CanTake(int? version = null) =>
        State == ReportState.NotProcessed && (version is null || version == Version);

    public bool CanComplete(Membership tester, int? version = null) =>
        State == ReportState.InProcessing && HandlerId == tester.Id && (version is null || version == Version);

    public bool CanCreateBug(Membership tester, bool? hasBug = null) =>
        CanComplete(tester) && !(hasBug ?? CreatedBug is not null);

    internal void RegisterBug(Bug bug)
    {
        CreatedBug = bug;
        Version++;
    }
}