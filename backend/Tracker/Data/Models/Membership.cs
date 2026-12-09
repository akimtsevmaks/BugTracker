using Tracker.Data.Enums;

namespace Tracker.Data.Models;

public sealed class Membership
{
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
    public ProjectRole Roles { get; private set; }
    public bool IsActive { get; private set; }

    public Project Project { get; private set; } = null!;
    public User User { get; private set; } = null!;

    public ICollection<Bug> AuthoredBugs { get; } = [];
    public ICollection<Bug> AssignedBugs { get; } = [];
    public ICollection<FixAttempt> SubmittedAttempts { get; } = [];
    public ICollection<Comment> Comments { get; } = [];
    public ICollection<HistoryEvent> Histories { get; } = [];
    public ICollection<Report> SubmittedReports { get; } = [];
    public ICollection<Report> HandledReports { get; } = [];

    public bool HasRole(ProjectRole role) => IsActive && (Roles & role) == role;

    public ProjectRole RolesRemovedBy(ProjectRole newRoles) => Roles & ~newRoles;

    internal void Activate(ProjectRole roles)
    {
        Roles = roles;
        IsActive = true;
    }

    internal void ChangeRoles(ProjectRole roles) => Roles = roles;

    internal void Deactivate() => IsActive = false;
}