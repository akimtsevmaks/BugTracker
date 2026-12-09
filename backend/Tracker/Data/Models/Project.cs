using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class Project
{
    private readonly List<Bug> _bugs = [];
    private readonly List<Membership> _memberships = [];
    private readonly List<Report> _reports = [];

    private Project() { }

    public Project(string name, string description, string repositoryUrl)
    {
        Name = name.Trim();
        Description = description.Trim();
        RepositoryUrl = repositoryUrl.Trim();
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public string RepositoryUrl { get; private set; } = null!;
    public bool IsArchived { get; private set; }

    public IReadOnlyCollection<Bug> Bugs => _bugs;
    public IReadOnlyCollection<Membership> Memberships => _memberships;
    public IReadOnlyCollection<Report> Reports => _reports;

    public bool Update(string? name, string? description, string? repositoryUrl)
    {
        if (IsArchived) return false;

        if (name is not null) Name = name.Trim();
        if (description is not null) Description = description.Trim();
        if (repositoryUrl is not null) RepositoryUrl = repositoryUrl.Trim();

        return true;
    }

    public bool Archive()
    {
        if (IsArchived) return false;

        IsArchived = true;
        return true;
    }

    public Outcome AddMember(User user, ProjectRole roles, out Membership? member)
    {
        member = null;

        if (IsArchived) return Outcome.NotFound;
        if (!user.IsActive) return Outcome.UserNotFound;
        if (!AreValidRoles(roles)) return Outcome.InvalidRoles;

        member = _memberships.SingleOrDefault(m => m.UserId == user.Id);

        if (member is null)
        {
            member = new Membership(this, user, roles);
            _memberships.Add(member);
            return Outcome.Done;
        }

        if (member.IsActive) return Outcome.AlreadyMember;

        member.Activate(roles);
        return Outcome.Done;
    }

    public Outcome ChangeMemberRoles(Membership member, ProjectRole roles, bool hasOpenTasks)
    {
        if (IsArchived || member.ProjectId != Id || !member.IsActive) return Outcome.NotFound;
        if (!AreValidRoles(roles)) return Outcome.InvalidRoles;
        if (hasOpenTasks) return Outcome.HasOpenTasks;

        member.ChangeRoles(roles);
        return Outcome.Done;
    }

    public Outcome RemoveMember(Membership member, bool hasOpenTasks)
    {
        if (IsArchived || member.ProjectId != Id || !member.IsActive) return Outcome.NotFound;
        if (hasOpenTasks) return Outcome.HasOpenTasks;

        member.Deactivate();
        return Outcome.Done;
    }

    public Outcome CreateBug(
        Membership author,
        string title,
        string description,
        string reproductionSteps,
        BugPriority priority,
        Report? sourceReport,
        IEnumerable<Attachment> attachments,
        string? priorityReason,
        out Bug? bug)
    {
        bug = null;

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(description) ||
            string.IsNullOrWhiteSpace(reproductionSteps) || !Enum.IsDefined(priority))
            return Outcome.InvalidData;

        if (sourceReport is not null && !sourceReport.CanCreateBug(author)) return Outcome.Conflict;

        bug = new Bug(this, author, title, description, reproductionSteps, priority, sourceReport, attachments,
            priorityReason);

        _bugs.Add(bug);
        sourceReport?.RegisterBug(bug);

        return Outcome.Done;
    }

    private static bool AreValidRoles(ProjectRole roles) =>
        roles != ProjectRole.None && (roles & ~(ProjectRole.Developer | ProjectRole.Tester | ProjectRole.TeamLead)) == 0;
}