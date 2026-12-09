using System.Linq.Expressions;
using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class Project
{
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

    private readonly List<Bug> _bugs = [];
    private readonly List<Membership> _memberships = [];
    private readonly List<Report> _reports = [];
    public IReadOnlyCollection<Bug> Bugs => _bugs;
    public IReadOnlyCollection<Membership> Memberships => _memberships;
    public IReadOnlyCollection<Report> Reports => _reports;

    internal static Expression<Func<Membership, bool>> ActiveMembers(Guid projectId, ProjectRole role) =>
        m => m.ProjectId == projectId && m.IsActive && m.User.IsActive && (m.Roles & (int)role) == (int)role;

    internal static Expression<Func<Membership, DeveloperLoad>> GetDeveloperLoad() =>
        developer => new DeveloperLoad(
            developer.Id,
            developer.UserId,
            developer.User.DisplayName,
            developer.User.Photo != null,
            developer.AssignedBugs.Count(bug => bug.State == BugState.InWork),
            developer.AssignedBugs.Count(bug => bug.State == BugState.OnReview),
            developer.AssignedBugs.Count(bug => bug.State == BugState.Closed),
            developer.AssignedBugs
                .Where(bug => bug.State == BugState.InWork || bug.State == BugState.OnReview)
                .Min(bug => bug.Deadline));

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

    public AddProjectMemberStatus AddMember(User user, ProjectRole roles, out Membership? member)
    {
        member = null;
        if (IsArchived) return AddProjectMemberStatus.ProjectNotFound;
        if (!user.IsActive) return AddProjectMemberStatus.UserNotFound;
        if (!Membership.AreValidRoles(roles)) return AddProjectMemberStatus.InvalidRoles;

        member = Memberships.SingleOrDefault(m => m.UserId == user.Id);
        if (member is null)
        {
            member = new Membership(this, user, roles);
            _memberships.Add(member);
        }
        else
        {
            if (member.IsActive) return AddProjectMemberStatus.AlreadyActive;
            member.Activate(roles);
        }

        return AddProjectMemberStatus.Added;
    }

    public ChangeProjectMemberRolesStatus ChangeMemberRoles(Membership member, ProjectRole roles, bool hasOutstandingTasks)
    {
        if (IsArchived || member.ProjectId != Id || !member.IsActive)
            return ChangeProjectMemberRolesStatus.MemberNotFound;
        return member.ChangeRoles(roles, hasOutstandingTasks);
    }

    public ChangeProjectMemberRolesStatus RemoveMember(Membership member, bool hasOutstandingTasks)
    {
        if (IsArchived || member.ProjectId != Id || !member.IsActive)
            return ChangeProjectMemberRolesStatus.MemberNotFound;
        if (hasOutstandingTasks) return ChangeProjectMemberRolesStatus.OutstandingTasks;
        member.Deactivate();
        return ChangeProjectMemberRolesStatus.Changed;
    }

    public BugActionStatus CreateBug(Membership author, string title, string description, string reproductionSteps,
        BugPriority priority, Report? sourceReport, IEnumerable<Attachment> attachments, string? priorityReason,
        out Bug? bug)
    {
        bug = null;
        if (IsArchived || author.ProjectId != Id || !author.IsActive) return BugActionStatus.NotFound;
        if (!author.HasRole(ProjectRole.Tester)) return BugActionStatus.Forbidden;
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(description) ||
            string.IsNullOrWhiteSpace(reproductionSteps) || !Enum.IsDefined(priority))
            return BugActionStatus.Conflict;

        if (sourceReport is not null)
        {
            var status = sourceReport.EnsureCanCreateBug(author);
            if (status != BugActionStatus.Succeeded) return status;
        }

        bug = new Bug(this, author, title, description, reproductionSteps, priority, sourceReport, attachments, priorityReason);
        _bugs.Add(bug);
        sourceReport?.RegisterBug(bug);
        return BugActionStatus.Succeeded;
    }
}