using Microsoft.EntityFrameworkCore;
using Tracker.Data.Models;

namespace Tracker.Data;

public sealed class TrackerDbContext(DbContextOptions<TrackerDbContext> options) : DbContext(options)
{
    public DbSet<AdminAccount> AdminAccounts => Set<AdminAccount>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<FixAttempt> Attempts => Set<FixAttempt>();
    public DbSet<Bug> Bugs => Set<Bug>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<HistoryEvent> Histories => Set<HistoryEvent>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<User> Users => Set<User>();

    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasPostgresEnum("bugtracker", "attempt_result", [ "accepted", "returned" ])
            .HasPostgresEnum("bugtracker", "bug_priority", [ "low", "medium", "high" ])
            .HasPostgresEnum("bugtracker", "bug_state", [ "waiting", "in_work", "on_review", "closed" ])
            .HasPostgresEnum("bugtracker", "history_property", [ "state", "assignee", "priority", "deadline", "release_url" ])
            .HasPostgresEnum("bugtracker", "report_state", [ "not_processed", "in_processing", "processed" ]);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TrackerDbContext).Assembly);
    }
}