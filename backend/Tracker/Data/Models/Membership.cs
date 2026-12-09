using System.Linq.Expressions;
using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class Membership
{
    private const ProjectRole AllRoles = ProjectRole.Developer | ProjectRole.Tester | ProjectRole.TeamLead;

    private Membership() { }

    internal Membership(Project project, User user, ProjectRole roles)
    {
        Project = project;
        ProjectId = project.Id;
        User = user;
        UserId = user.Id;
        Activate(roles);
    }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid UserId { get; private set; }
    public int Roles { get; private set; }
    public bool IsActive { get; private set; }

    public ICollection<FixAttempt> SubmittedAttempts { get; } = [];
    public ICollection<Bug> AuthoredBugs { get; } = [];
    public ICollection<Bug> AssignedBugs { get; } = [];
    public ICollection<Comment> Comments { get; } = [];
    public ICollection<HistoryEvent> Histories { get; } = [];
    public Project Project { get; private set; } = null!;
    public ICollection<Report> SubmittedReports { get; } = [];
    public ICollection<Report> HandledReports { get; } = [];
    public User User { get; private set; } = null!;

    internal static bool AreValidRoles(ProjectRole roles) => roles != 0 && (roles & ~AllRoles) == 0;

    public bool HasRole(ProjectRole role) => IsActive && AreValidRoles(role) && ((ProjectRole)Roles & role) == role;

    internal static Expression<Func<Bug, bool>> CurrentDeveloperTasks(Guid projectId, Guid memberId) =>
        b => b.ProjectId == projectId && b.AssigneeId == memberId
             && (b.State == BugState.InWork || b.State == BugState.OnReview);

    internal static Expression<Func<Report, bool>> CurrentTesterTasks(Guid projectId, Guid memberId) =>
        r => r.ProjectId == projectId && r.HandlerId == memberId && r.State == ReportState.InProcessing;

    internal void Activate(ProjectRole roles)
    {
        Roles = (int)roles;
        IsActive = true;
    }

    internal ProjectRole RolesRemovedBy(ProjectRole newRoles) => (ProjectRole)Roles & ~newRoles;

    internal ChangeProjectMemberRolesStatus ChangeRoles(ProjectRole roles, bool hasOutstandingTasks)
    {
        if (!AreValidRoles(roles)) return ChangeProjectMemberRolesStatus.InvalidRoles;
        if (hasOutstandingTasks) return ChangeProjectMemberRolesStatus.OutstandingTasks;
        Roles = (int)roles;
        return ChangeProjectMemberRolesStatus.Changed;
    }

    internal void Deactivate() => IsActive = false;
}