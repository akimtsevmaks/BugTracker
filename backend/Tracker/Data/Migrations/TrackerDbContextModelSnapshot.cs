using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Tracker.Data;
using Tracker.Data.Enums;

#nullable disable

namespace Tracker.Data.Migrations;

[DbContext(typeof(TrackerDbContext))]
partial class TrackerDbContextModelSnapshot : ModelSnapshot
{
    public override string LastMigrationId => "20261209143354_Initial";

    protected override void BuildModel(ModelBuilder modelBuilder)
    {
#pragma warning disable 612, 618
        modelBuilder
            .HasAnnotation("ProductVersion", "11.0.0")
            .HasAnnotation("Relational:MaxIdentifierLength", 63);

        NpgsqlModelBuilderExtensions.HasPostgresEnum(modelBuilder, "bugtracker", "attempt_result", new[] { "accepted", "returned" });
        NpgsqlModelBuilderExtensions.HasPostgresEnum(modelBuilder, "bugtracker", "bug_priority", new[] { "low", "medium", "high" });
        NpgsqlModelBuilderExtensions.HasPostgresEnum(modelBuilder, "bugtracker", "bug_state", new[] { "waiting", "in_work", "on_review", "closed" });
        NpgsqlModelBuilderExtensions.HasPostgresEnum(modelBuilder, "bugtracker", "history_property", new[] { "state", "assignee", "priority", "deadline", "release_url" });
        NpgsqlModelBuilderExtensions.HasPostgresEnum(modelBuilder, "bugtracker", "report_state", new[] { "not_processed", "in_processing", "processed" });
        NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

        modelBuilder.Entity("Tracker.Data.Models.Administrator", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("uuidv7()");

                b.Property<string>("DisplayName")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("display_name");

                b.Property<string>("Login")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("login");

                b.Property<string>("NormalizedLogin")
                    .IsRequired()
                    .ValueGeneratedOnAddOrUpdate()
                    .HasColumnType("text")
                    .HasColumnName("normalized_login")
                    .HasComputedColumnSql("lower(btrim((login)::text))", true);

                b.Property<string>("PasswordHash")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("password_hash");

                b.Property<DateTime>("RegisteredAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("registered_at")
                    .HasDefaultValueSql("now()");

                b.HasKey("Id")
                    .HasName("admin_accounts_pkey");

                b.HasIndex(new[] { "NormalizedLogin" }, "admin_accounts_normalized_login_key")
                    .IsUnique();

                b.ToTable("admin_accounts", "bugtracker");
            });

        modelBuilder.Entity("Tracker.Data.Models.Attachment", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("uuidv7()");

                b.Property<Guid?>("BugId")
                    .HasColumnType("uuid")
                    .HasColumnName("bug_id");

                b.Property<byte[]>("Bytes")
                    .IsRequired()
                    .HasColumnType("bytea")
                    .HasColumnName("bytes");

                b.Property<Guid?>("CommentId")
                    .HasColumnType("uuid")
                    .HasColumnName("comment_id");

                b.Property<string>("ContentType")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("content_type");

                b.Property<string>("FileName")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("file_name");

                b.Property<Guid?>("ReportId")
                    .HasColumnType("uuid")
                    .HasColumnName("report_id");

                b.HasKey("Id")
                    .HasName("attachments_pkey");

                b.HasIndex(new[] { "BugId" }, "attachments_bug_id_idx");

                b.HasIndex(new[] { "CommentId" }, "attachments_comment_id_idx");

                b.HasIndex(new[] { "ReportId" }, "attachments_report_id_idx");

                b.ToTable("attachments", "bugtracker", t =>
                    {
                        t.HasCheckConstraint("attachments_bytes_check", "octet_length(bytes) <= 3145728");

                        t.HasCheckConstraint("attachments_check", "num_nonnulls(bug_id, report_id, comment_id) = 1");
                    });
            });

        modelBuilder.Entity("Tracker.Data.Models.Bug", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("uuidv7()");

                b.Property<Guid?>("AssigneeId")
                    .HasColumnType("uuid")
                    .HasColumnName("assignee_id");

                b.Property<Guid>("AuthorId")
                    .HasColumnType("uuid")
                    .HasColumnName("author_id");

                b.Property<DateTime>("CreatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("created_at")
                    .HasDefaultValueSql("now()");

                b.Property<DateOnly?>("Deadline")
                    .HasColumnType("date")
                    .HasColumnName("deadline");

                b.Property<string>("Description")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("description");

                b.Property<BugPriority>("Priority")
                    .HasColumnType("bugtracker.bug_priority")
                    .HasColumnName("priority");

                b.Property<Guid>("ProjectId")
                    .HasColumnType("uuid")
                    .HasColumnName("project_id");

                b.Property<string>("ReleaseUrl")
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("release_url");

                b.Property<string>("ReproductionSteps")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("reproduction_steps");

                b.Property<Guid?>("SourceReportId")
                    .HasColumnType("uuid")
                    .HasColumnName("source_report_id");

                b.Property<BugState>("State")
                    .HasColumnType("bugtracker.bug_state")
                    .HasColumnName("state");

                b.Property<string>("Title")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("title");

                b.Property<int>("Version")
                    .IsConcurrencyToken()
                    .ValueGeneratedOnAdd()
                    .HasColumnType("integer")
                    .HasDefaultValue(1)
                    .HasColumnName("version");

                b.HasKey("Id")
                    .HasName("bugs_pkey");

                b.HasAlternateKey("ProjectId", "Id")
                    .HasName("bugs_project_id_id_key");

                b.HasIndex("ProjectId", "SourceReportId")
                    .IsUnique()
                    .HasDatabaseName("bugs_source_report_id_key");

                b.HasIndex(new[] { "ProjectId", "AssigneeId", "State", "Deadline" }, "bugs_project_id_assignee_id_state_deadline_idx");

                b.HasIndex(new[] { "ProjectId", "AuthorId" }, "bugs_project_id_author_id_idx");

                b.HasIndex(new[] { "ProjectId", "State", "CreatedAt" }, "bugs_project_id_state_created_at_idx");

                b.ToTable("bugs", "bugtracker", t =>
                    {
                        t.HasCheckConstraint("bugs_check", "(state = 'waiting' AND assignee_id IS NULL AND release_url IS NULL)\nOR (state IN ('in_work', 'on_review') AND assignee_id IS NOT NULL AND release_url IS NULL)\nOR (state = 'closed' AND assignee_id IS NOT NULL AND release_url IS NOT NULL)");

                        t.HasCheckConstraint("bugs_version_check", "version > 0");
                    });
            });

        modelBuilder.Entity("Tracker.Data.Models.Comment", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("uuidv7()");

                b.Property<Guid>("AuthorId")
                    .HasColumnType("uuid")
                    .HasColumnName("author_id");

                b.Property<Guid>("BugId")
                    .HasColumnType("uuid")
                    .HasColumnName("bug_id");

                b.Property<DateTime>("CreatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("created_at")
                    .HasDefaultValueSql("now()");

                b.Property<bool>("IsPinned")
                    .HasColumnType("boolean")
                    .HasColumnName("is_pinned");

                b.Property<Guid>("ProjectId")
                    .HasColumnType("uuid")
                    .HasColumnName("project_id");

                b.Property<string>("Text")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("text");

                b.HasKey("Id")
                    .HasName("comments_pkey");

                b.HasIndex(new[] { "BugId", "CreatedAt" }, "comments_bug_id_created_at_idx");

                b.HasIndex(new[] { "ProjectId", "AuthorId" }, "comments_project_id_author_id_idx");

                b.HasIndex(new[] { "ProjectId", "BugId" }, "comments_project_id_bug_id_idx");

                b.ToTable("comments", "bugtracker");
            });

        modelBuilder.Entity("Tracker.Data.Models.FixAttempt", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("uuidv7()");

                b.Property<Guid>("BugId")
                    .HasColumnType("uuid")
                    .HasColumnName("bug_id");

                b.Property<DateTime>("CreatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("created_at")
                    .HasDefaultValueSql("now()");

                b.Property<string[]>("Links")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty[]")
                    .HasColumnName("links");

                b.Property<Guid>("ProjectId")
                    .HasColumnType("uuid")
                    .HasColumnName("project_id");

                b.Property<Guid?>("ReviewerId")
                    .HasColumnType("uuid")
                    .HasColumnName("reviewer_id");

                b.Property<Guid>("SubmittedById")
                    .HasColumnType("uuid")
                    .HasColumnName("submitted_by_id");

                b.HasKey("Id")
                    .HasName("attempts_pkey");

                b.HasIndex(new[] { "BugId", "CreatedAt" }, "attempts_bug_id_created_at_idx");

                b.HasIndex(new[] { "BugId" }, "attempts_bug_id_idx")
                    .IsUnique()
                    .HasFilter("(result IS NULL)");

                b.HasIndex(new[] { "ProjectId", "BugId" }, "attempts_project_id_bug_id_idx");

                b.HasIndex(new[] { "ProjectId", "ReviewerId" }, "attempts_project_id_reviewer_id_idx");

                b.HasIndex(new[] { "ProjectId", "SubmittedById" }, "attempts_project_id_submitted_by_id_idx");

                b.ToTable("attempts", "bugtracker", t =>
                    {
                        t.HasCheckConstraint("attempts_check", "(result IS NULL AND reviewer_id IS NULL AND reviewed_at IS NULL AND reason IS NULL)\nOR\n(result IS NOT NULL AND reviewer_id IS NOT NULL AND reviewed_at IS NOT NULL\n AND ((result = 'accepted' AND reason IS NULL)\n      OR (result = 'returned' AND reason IS NOT NULL)))");

                        t.HasCheckConstraint("attempts_check1", "reviewed_at IS NULL OR reviewed_at >= created_at");

                        t.HasCheckConstraint("attempts_links_check", "cardinality(links) BETWEEN 1 AND 20\nAND array_ndims(links) = 1\nAND array_position(links, NULL::bugtracker.nonempty) IS NULL");
                    });
            });

        modelBuilder.Entity("Tracker.Data.Models.HistoryEvent", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("uuidv7()");

                b.Property<Guid>("ActorId")
                    .HasColumnType("uuid")
                    .HasColumnName("actor_id");

                b.Property<Guid>("BugId")
                    .HasColumnType("uuid")
                    .HasColumnName("bug_id");

                b.Property<DateTime>("CreatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("created_at")
                    .HasDefaultValueSql("now()");

                b.Property<string>("NewValue")
                    .HasColumnType("text")
                    .HasColumnName("new_value");

                b.Property<string>("OldValue")
                    .HasColumnType("text")
                    .HasColumnName("old_value");

                b.Property<Guid>("OperationId")
                    .HasColumnType("uuid")
                    .HasColumnName("operation_id");

                b.Property<Guid>("ProjectId")
                    .HasColumnType("uuid")
                    .HasColumnName("project_id");

                b.Property<HistoryProperty>("Property")
                    .HasColumnType("bugtracker.history_property")
                    .HasColumnName("property");

                b.Property<string>("Reason")
                    .HasColumnType("text")
                    .HasColumnName("reason");

                b.HasKey("Id")
                    .HasName("history_pkey");

                b.HasAlternateKey("BugId", "OperationId", "Property")
                    .HasName("history_bug_id_operation_id_property_key");

                b.HasIndex(new[] { "BugId", "CreatedAt", "Id" }, "history_bug_id_created_at_id_idx");

                b.HasIndex(new[] { "ProjectId", "ActorId" }, "history_project_id_actor_id_idx");

                b.HasIndex(new[] { "ProjectId", "BugId" }, "history_project_id_bug_id_idx");

                b.ToTable("history", "bugtracker", t =>
                    {
                        t.HasCheckConstraint("history_check", "old_value IS DISTINCT FROM new_value");

                        t.HasCheckConstraint("history_check1", "property NOT IN ('priority', 'deadline')\nOR (reason IS NOT NULL AND reason ~ '[^[:space:]]')");
                    });
            });

        modelBuilder.Entity("Tracker.Data.Models.Membership", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("uuidv7()");

                b.Property<bool>("IsActive")
                    .HasColumnType("boolean")
                    .HasColumnName("is_active");

                b.Property<Guid>("ProjectId")
                    .HasColumnType("uuid")
                    .HasColumnName("project_id");

                b.Property<int>("Roles")
                    .HasColumnType("integer")
                    .HasColumnName("roles");

                b.Property<Guid>("UserId")
                    .HasColumnType("uuid")
                    .HasColumnName("user_id");

                b.HasKey("Id")
                    .HasName("members_pkey");

                b.HasAlternateKey("ProjectId", "Id")
                    .HasName("members_project_id_id_key");

                b.HasIndex(new[] { "ProjectId", "UserId" }, "members_project_id_user_id_key")
                    .IsUnique();

                b.HasIndex(new[] { "UserId", "IsActive" }, "members_user_id_is_active_idx");

                b.ToTable("members", "bugtracker", t =>
                    {
                        t.HasCheckConstraint("members_check", "NOT is_active OR roles > 0");

                        t.HasCheckConstraint("members_roles_check", "roles BETWEEN 0 AND 7");
                    });
            });

        modelBuilder.Entity("Tracker.Data.Models.Notification", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("uuidv7()");

                b.Property<Guid>("BugId")
                    .HasColumnType("uuid")
                    .HasColumnName("bug_id");

                b.Property<DateTime>("CreatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("created_at")
                    .HasDefaultValueSql("now()");

                b.Property<bool>("IsRead")
                    .HasColumnType("boolean")
                    .HasColumnName("is_read");

                b.Property<string>("Text")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("text");

                b.Property<Guid>("UserId")
                    .HasColumnType("uuid")
                    .HasColumnName("user_id");

                b.HasKey("Id")
                    .HasName("notifications_pkey");

                b.HasIndex(new[] { "BugId" }, "notifications_bug_id_idx");

                b.HasIndex(new[] { "UserId", "CreatedAt", "Id" }, "notifications_user_id_created_at_id_idx");

                b.ToTable("notifications", "bugtracker");
            });

        modelBuilder.Entity("Tracker.Data.Models.Project", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("uuidv7()");

                b.Property<string>("Description")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("description");

                b.Property<bool>("IsArchived")
                    .HasColumnType("boolean")
                    .HasColumnName("is_archived");

                b.Property<string>("Name")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("name");

                b.Property<string>("RepositoryUrl")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("repository_url");

                b.HasKey("Id")
                    .HasName("projects_pkey");

                b.ToTable("projects", "bugtracker");
            });

        modelBuilder.Entity("Tracker.Data.Models.Report", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("uuidv7()");

                b.Property<string>("Content")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("content");

                b.Property<DateTime>("CreatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("created_at")
                    .HasDefaultValueSql("now()");

                b.Property<string>("Explanation")
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("explanation");

                b.Property<Guid?>("HandlerId")
                    .HasColumnType("uuid")
                    .HasColumnName("handler_id");

                b.Property<Guid>("ProjectId")
                    .HasColumnType("uuid")
                    .HasColumnName("project_id");

                b.Property<string>("ReproductionSteps")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("reproduction_steps");

                b.Property<Guid>("SenderId")
                    .HasColumnType("uuid")
                    .HasColumnName("sender_id");

                b.Property<ReportState>("State")
                    .HasColumnType("bugtracker.report_state")
                    .HasColumnName("state");

                b.Property<int>("Version")
                    .IsConcurrencyToken()
                    .ValueGeneratedOnAdd()
                    .HasColumnType("integer")
                    .HasDefaultValue(1)
                    .HasColumnName("version");

                b.HasKey("Id")
                    .HasName("reports_pkey");

                b.HasAlternateKey("ProjectId", "Id")
                    .HasName("reports_project_id_id_key");

                b.HasIndex(new[] { "ProjectId", "HandlerId" }, "reports_project_id_handler_id_idx");

                b.HasIndex(new[] { "ProjectId", "SenderId" }, "reports_project_id_sender_id_idx");

                b.HasIndex(new[] { "ProjectId", "State", "CreatedAt" }, "reports_project_id_state_created_at_idx");

                b.ToTable("reports", "bugtracker", t =>
                    {
                        t.HasCheckConstraint("reports_check1", "(state = 'not_processed' AND handler_id IS NULL AND explanation IS NULL)\nOR (state = 'in_processing' AND handler_id IS NOT NULL AND explanation IS NULL)\nOR (state = 'processed' AND handler_id IS NOT NULL)");

                        t.HasCheckConstraint("reports_version_check", "version > 0");
                    });
            });

        modelBuilder.Entity("Tracker.Data.Models.User", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("uuidv7()");

                b.Property<string>("DisplayName")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("display_name");

                b.Property<bool>("IsActive")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("boolean")
                    .HasDefaultValue(true)
                    .HasColumnName("is_active");

                b.Property<string>("Login")
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("login");

                b.Property<string>("NormalizedLogin")
                    .IsRequired()
                    .ValueGeneratedOnAddOrUpdate()
                    .HasColumnType("text")
                    .HasColumnName("normalized_login")
                    .HasComputedColumnSql("lower(btrim((login)::text))", true);

                b.Property<string>("PasswordHash")
                    .IsConcurrencyToken()
                    .IsRequired()
                    .HasColumnType("bugtracker.nonempty")
                    .HasColumnName("password_hash");

                b.Property<DateTime>("RegisteredAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("registered_at")
                    .HasDefaultValueSql("now()");

                b.HasKey("Id")
                    .HasName("users_pkey");

                b.HasIndex(new[] { "NormalizedLogin" }, "users_normalized_login_key")
                    .IsUnique();

                b.ToTable("users", "bugtracker");
            });

        modelBuilder.Entity("Tracker.Data.Models.UserPhoto", b =>
            {
                b.Property<Guid>("UserId")
                    .HasColumnType("uuid")
                    .HasColumnName("user_id");

                b.Property<byte[]>("Bytes")
                    .IsRequired()
                    .HasColumnType("bytea")
                    .HasColumnName("bytes");

                b.Property<string>("ContentType")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("content_type");

                b.HasKey("UserId")
                    .HasName("user_photos_pkey");

                b.ToTable("user_photos", "bugtracker", t =>
                    {
                        t.HasCheckConstraint("user_photos_bytes_check", "octet_length(bytes) BETWEEN 1 AND 3145728");

                        t.HasCheckConstraint("user_photos_content_type_check", "content_type IN ('image/png', 'image/jpeg')");
                    });
            });

        modelBuilder.Entity("Tracker.Data.Models.Attachment", b =>
            {
                b.HasOne("Tracker.Data.Models.Bug", "Bug")
                    .WithMany("Attachments")
                    .HasForeignKey("BugId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .HasConstraintName("attachments_bug_id_fkey");

                b.HasOne("Tracker.Data.Models.Comment", "Comment")
                    .WithMany("Attachments")
                    .HasForeignKey("CommentId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .HasConstraintName("attachments_comment_id_fkey");

                b.HasOne("Tracker.Data.Models.Report", "Report")
                    .WithMany("Attachments")
                    .HasForeignKey("ReportId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .HasConstraintName("attachments_report_id_fkey");

                b.Navigation("Bug");

                b.Navigation("Comment");

                b.Navigation("Report");
            });

        modelBuilder.Entity("Tracker.Data.Models.Bug", b =>
            {
                b.HasOne("Tracker.Data.Models.Project", "Project")
                    .WithMany("Bugs")
                    .HasForeignKey("ProjectId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("bugs_project_id_fkey");

                b.HasOne("Tracker.Data.Models.Membership", "Assignee")
                    .WithMany("AssignedBugs")
                    .HasForeignKey("ProjectId", "AssigneeId")
                    .HasPrincipalKey("ProjectId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .HasConstraintName("bugs_project_id_assignee_id_fkey");

                b.HasOne("Tracker.Data.Models.Membership", "Author")
                    .WithMany("AuthoredBugs")
                    .HasForeignKey("ProjectId", "AuthorId")
                    .HasPrincipalKey("ProjectId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("bugs_project_id_author_id_fkey");

                b.HasOne("Tracker.Data.Models.Report", "SourceReport")
                    .WithOne("CreatedBug")
                    .HasForeignKey("Tracker.Data.Models.Bug", "ProjectId", "SourceReportId")
                    .HasPrincipalKey("Tracker.Data.Models.Report", "ProjectId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .HasConstraintName("bugs_project_id_source_report_id_fkey");

                b.Navigation("Assignee");

                b.Navigation("Author");

                b.Navigation("Project");

                b.Navigation("SourceReport");
            });

        modelBuilder.Entity("Tracker.Data.Models.Comment", b =>
            {
                b.HasOne("Tracker.Data.Models.Membership", "Author")
                    .WithMany("Comments")
                    .HasForeignKey("ProjectId", "AuthorId")
                    .HasPrincipalKey("ProjectId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("comments_project_id_author_id_fkey");

                b.HasOne("Tracker.Data.Models.Bug", "Bug")
                    .WithMany("Comments")
                    .HasForeignKey("ProjectId", "BugId")
                    .HasPrincipalKey("ProjectId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("comments_project_id_bug_id_fkey");

                b.Navigation("Author");

                b.Navigation("Bug");
            });

        modelBuilder.Entity("Tracker.Data.Models.FixAttempt", b =>
            {
                b.HasOne("Tracker.Data.Models.Bug", "Bug")
                    .WithMany("Attempts")
                    .HasForeignKey("ProjectId", "BugId")
                    .HasPrincipalKey("ProjectId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("attempts_project_id_bug_id_fkey");

                b.HasOne("Tracker.Data.Models.Membership", "Reviewer")
                    .WithMany()
                    .HasForeignKey("ProjectId", "ReviewerId")
                    .HasPrincipalKey("ProjectId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .HasConstraintName("attempts_project_id_reviewer_id_fkey");

                b.HasOne("Tracker.Data.Models.Membership", "SubmittedBy")
                    .WithMany("SubmittedAttempts")
                    .HasForeignKey("ProjectId", "SubmittedById")
                    .HasPrincipalKey("ProjectId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("attempts_project_id_submitted_by_id_fkey");

                b.OwnsOne("Tracker.Data.Models.Review", "Review", b1 =>
                    {
                        b1.Property<Guid>("AttemptId")
                            .ValueGeneratedOnAdd()
                            .HasColumnType("uuid");

                        b1.Property<string>("Reason")
                            .HasColumnType("bugtracker.nonempty")
                            .HasColumnName("reason");

                        b1.Property<AttemptResult>("Result")
                            .HasColumnType("bugtracker.attempt_result")
                            .HasColumnName("result");

                        b1.Property<DateTime>("ReviewedAt")
                            .HasColumnType("timestamp with time zone")
                            .HasColumnName("reviewed_at");

                        b1.HasKey("AttemptId");

                        b1.ToTable("attempts", "bugtracker");

                        b1.WithOwner("Attempt")
                            .HasForeignKey("AttemptId");

                        b1.Navigation("Attempt");
                    });

                b.Navigation("Bug");

                b.Navigation("Review");

                b.Navigation("Reviewer");

                b.Navigation("SubmittedBy");
            });

        modelBuilder.Entity("Tracker.Data.Models.HistoryEvent", b =>
            {
                b.HasOne("Tracker.Data.Models.Membership", "Actor")
                    .WithMany("Histories")
                    .HasForeignKey("ProjectId", "ActorId")
                    .HasPrincipalKey("ProjectId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("history_project_id_actor_id_fkey");

                b.HasOne("Tracker.Data.Models.Bug", "Bug")
                    .WithMany("Histories")
                    .HasForeignKey("ProjectId", "BugId")
                    .HasPrincipalKey("ProjectId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("history_project_id_bug_id_fkey");

                b.Navigation("Actor");

                b.Navigation("Bug");
            });

        modelBuilder.Entity("Tracker.Data.Models.Membership", b =>
            {
                b.HasOne("Tracker.Data.Models.Project", "Project")
                    .WithMany("Memberships")
                    .HasForeignKey("ProjectId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("members_project_id_fkey");

                b.HasOne("Tracker.Data.Models.User", "User")
                    .WithMany("Memberships")
                    .HasForeignKey("UserId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("members_user_id_fkey");

                b.Navigation("Project");

                b.Navigation("User");
            });

        modelBuilder.Entity("Tracker.Data.Models.Notification", b =>
            {
                b.HasOne("Tracker.Data.Models.Bug", "Bug")
                    .WithMany("Notifications")
                    .HasForeignKey("BugId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("notifications_bug_id_fkey");

                b.HasOne("Tracker.Data.Models.User", "User")
                    .WithMany("Notifications")
                    .HasForeignKey("UserId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("notifications_user_id_fkey");

                b.Navigation("Bug");

                b.Navigation("User");
            });

        modelBuilder.Entity("Tracker.Data.Models.Report", b =>
            {
                b.HasOne("Tracker.Data.Models.Project", "Project")
                    .WithMany("Reports")
                    .HasForeignKey("ProjectId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("reports_project_id_fkey");

                b.HasOne("Tracker.Data.Models.Membership", "Handler")
                    .WithMany("HandledReports")
                    .HasForeignKey("ProjectId", "HandlerId")
                    .HasPrincipalKey("ProjectId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .HasConstraintName("reports_project_id_handler_id_fkey");

                b.HasOne("Tracker.Data.Models.Membership", "Sender")
                    .WithMany("SubmittedReports")
                    .HasForeignKey("ProjectId", "SenderId")
                    .HasPrincipalKey("ProjectId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("reports_project_id_sender_id_fkey");

                b.Navigation("Handler");

                b.Navigation("Project");

                b.Navigation("Sender");
            });

        modelBuilder.Entity("Tracker.Data.Models.UserPhoto", b =>
            {
                b.HasOne("Tracker.Data.Models.User", null)
                    .WithOne("Photo")
                    .HasForeignKey("Tracker.Data.Models.UserPhoto", "UserId")
                    .OnDelete(DeleteBehavior.Cascade)
                    .IsRequired()
                    .HasConstraintName("user_photos_user_id_fkey");
            });

        modelBuilder.Entity("Tracker.Data.Models.Bug", b =>
            {
                b.Navigation("Attachments");

                b.Navigation("Attempts");

                b.Navigation("Comments");

                b.Navigation("Histories");

                b.Navigation("Notifications");
            });

        modelBuilder.Entity("Tracker.Data.Models.Comment", b =>
            {
                b.Navigation("Attachments");
            });

        modelBuilder.Entity("Tracker.Data.Models.Membership", b =>
            {
                b.Navigation("AssignedBugs");

                b.Navigation("AuthoredBugs");

                b.Navigation("Comments");

                b.Navigation("HandledReports");

                b.Navigation("Histories");

                b.Navigation("SubmittedAttempts");

                b.Navigation("SubmittedReports");
            });

        modelBuilder.Entity("Tracker.Data.Models.Project", b =>
            {
                b.Navigation("Bugs");

                b.Navigation("Memberships");

                b.Navigation("Reports");
            });

        modelBuilder.Entity("Tracker.Data.Models.Report", b =>
            {
                b.Navigation("Attachments");

                b.Navigation("CreatedBug");
            });

        modelBuilder.Entity("Tracker.Data.Models.User", b =>
            {
                b.Navigation("Memberships");

                b.Navigation("Notifications");

                b.Navigation("Photo");
            });
#pragma warning restore 612, 618
    }
}