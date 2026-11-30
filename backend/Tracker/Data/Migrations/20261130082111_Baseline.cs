using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Tracker.Data.Enums;

#nullable disable

namespace Tracker.Data.Migrations;

/// <inheritdoc />
public partial class _20261130082111_Baseline : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "bugtracker");
        
        migrationBuilder.Sql("""
                             CREATE DOMAIN bugtracker.nonempty AS text
                                 CONSTRAINT nonempty_check CHECK (VALUE ~ '[^[:space:]]'::text);
                             """);

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:bugtracker.attempt_result", "accepted,returned")
            .Annotation("Npgsql:Enum:bugtracker.bug_priority", "low,medium,high")
            .Annotation("Npgsql:Enum:bugtracker.bug_state", "waiting,in_work,on_review,closed")
            .Annotation("Npgsql:Enum:bugtracker.channel_type", "vk,telegram,gmail,max")
            .Annotation("Npgsql:Enum:bugtracker.delivery_status", "pending,sending,sent,failed")
            .Annotation("Npgsql:Enum:bugtracker.history_property", "state,assignee,priority,deadline,release_url")
            .Annotation("Npgsql:Enum:bugtracker.report_state", "not_processed,in_processing,processed");

        migrationBuilder.CreateTable(
            name: "admin_accounts",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                login = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                normalized_login = table.Column<string>(type: "text", nullable: false, computedColumnSql: "lower(btrim((login)::text))", stored: true),
                display_name = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                password_hash = table.Column<string>(type: "bugtracker.nonempty", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("admin_accounts_pkey", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "projects",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                name = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                description = table.Column<string>(type: "text", nullable: false),
                repository_url = table.Column<string>(type: "text", nullable: false),
                is_archived = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("projects_pkey", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "users",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                login = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                normalized_login = table.Column<string>(type: "text", nullable: false, computedColumnSql: "lower(btrim((login)::text))", stored: true),
                display_name = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                password_hash = table.Column<string>(type: "bugtracker.nonempty", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("users_pkey", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "admin_channels",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                channel = table.Column<ChannelType>(type: "bugtracker.channel_type", nullable: false),
                destination = table.Column<string>(type: "text", nullable: false),
                enabled = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("admin_channels_pkey", x => x.id);
                table.UniqueConstraint("admin_channels_admin_id_channel_key", x => new { x.admin_id, x.channel });
                table.CheckConstraint("admin_channels_check", "NOT enabled OR destination ~ '[^[:space:]]'");
                table.ForeignKey(
                    name: "admin_channels_admin_id_fkey",
                    column: x => x.admin_id,
                    principalSchema: "bugtracker",
                    principalTable: "admin_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "report_sources",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                key_hash = table.Column<string>(type: "text", nullable: true),
                normalized_name = table.Column<string>(type: "text", nullable: true, computedColumnSql: "lower(btrim((name)::text))", stored: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("report_sources_pkey", x => x.id);
                table.UniqueConstraint("AK_report_sources_project_id_id", x => new { x.project_id, x.id });
                table.ForeignKey(
                    name: "report_sources_project_id_fkey",
                    column: x => x.project_id,
                    principalSchema: "bugtracker",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "channels",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                channel = table.Column<ChannelType>(type: "bugtracker.channel_type", nullable: false),
                destination = table.Column<string>(type: "text", nullable: false),
                enabled = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("channels_pkey", x => x.id);
                table.UniqueConstraint("channels_user_id_channel_key", x => new { x.user_id, x.channel });
                table.CheckConstraint("channels_check", "NOT enabled OR destination ~ '[^[:space:]]'");
                table.ForeignKey(
                    name: "channels_user_id_fkey",
                    column: x => x.user_id,
                    principalSchema: "bugtracker",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "members",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                roles = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("members_pkey", x => x.id);
                table.UniqueConstraint("AK_members_project_id_id", x => new { x.project_id, x.id });
                table.CheckConstraint("members_check", "NOT is_active OR roles > 0");
                table.CheckConstraint("members_roles_check", "roles BETWEEN 0 AND 7");
                table.ForeignKey(
                    name: "members_project_id_fkey",
                    column: x => x.project_id,
                    principalSchema: "bugtracker",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "members_user_id_fkey",
                    column: x => x.user_id,
                    principalSchema: "bugtracker",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "reports",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                sender_id = table.Column<Guid>(type: "uuid", nullable: true),
                external_source_id = table.Column<Guid>(type: "uuid", nullable: true),
                external_id = table.Column<string>(type: "bugtracker.nonempty", nullable: true),
                content = table.Column<string>(type: "text", nullable: false),
                state = table.Column<ReportState>(type: "bugtracker.report_state", nullable: false),
                handler_id = table.Column<Guid>(type: "uuid", nullable: true),
                explanation = table.Column<string>(type: "bugtracker.nonempty", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                version = table.Column<int>(type: "integer", nullable: false, defaultValue: 1)
            },
            constraints: table =>
            {
                table.PrimaryKey("reports_pkey", x => x.id);
                table.UniqueConstraint("AK_reports_project_id_id", x => new { x.project_id, x.id });
                table.CheckConstraint("reports_check", "(sender_id IS NOT NULL AND external_source_id IS NULL AND external_id IS NULL)\r\nOR (sender_id IS NULL AND external_source_id IS NOT NULL AND external_id IS NOT NULL)");
                table.CheckConstraint("reports_check1", "(state = 'not_processed' AND handler_id IS NULL AND explanation IS NULL)\r\nOR (state = 'in_processing' AND handler_id IS NOT NULL AND explanation IS NULL)\r\nOR (state = 'processed' AND handler_id IS NOT NULL)");
                table.CheckConstraint("reports_version_check", "version > 0");
                table.ForeignKey(
                    name: "reports_project_id_external_source_id_fkey",
                    columns: x => new { x.project_id, x.external_source_id },
                    principalSchema: "bugtracker",
                    principalTable: "report_sources",
                    principalColumns: new[] { "project_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "reports_project_id_fkey",
                    column: x => x.project_id,
                    principalSchema: "bugtracker",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "reports_project_id_handler_id_fkey",
                    columns: x => new { x.project_id, x.handler_id },
                    principalSchema: "bugtracker",
                    principalTable: "members",
                    principalColumns: new[] { "project_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "reports_project_id_sender_id_fkey",
                    columns: x => new { x.project_id, x.sender_id },
                    principalSchema: "bugtracker",
                    principalTable: "members",
                    principalColumns: new[] { "project_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "bugs",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                author_id = table.Column<Guid>(type: "uuid", nullable: false),
                source_report_id = table.Column<Guid>(type: "uuid", nullable: true),
                assignee_id = table.Column<Guid>(type: "uuid", nullable: true),
                title = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                description = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                reproduction_steps = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                priority = table.Column<BugPriority>(type: "bugtracker.bug_priority", nullable: false),
                state = table.Column<BugState>(type: "bugtracker.bug_state", nullable: false),
                deadline = table.Column<DateOnly>(type: "date", nullable: true),
                release_url = table.Column<string>(type: "bugtracker.nonempty", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                version = table.Column<int>(type: "integer", nullable: false, defaultValue: 1)
            },
            constraints: table =>
            {
                table.PrimaryKey("bugs_pkey", x => x.id);
                table.UniqueConstraint("AK_bugs_project_id_id", x => new { x.project_id, x.id });
                table.CheckConstraint("bugs_check", "(state = 'waiting' AND assignee_id IS NULL AND release_url IS NULL)\r\nOR (state IN ('in_work', 'on_review') AND assignee_id IS NOT NULL AND release_url IS NULL)\r\nOR (state = 'closed' AND assignee_id IS NOT NULL AND release_url IS NOT NULL)");
                table.CheckConstraint("bugs_version_check", "version > 0");
                table.ForeignKey(
                    name: "bugs_project_id_assignee_id_fkey",
                    columns: x => new { x.project_id, x.assignee_id },
                    principalSchema: "bugtracker",
                    principalTable: "members",
                    principalColumns: new[] { "project_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "bugs_project_id_author_id_fkey",
                    columns: x => new { x.project_id, x.author_id },
                    principalSchema: "bugtracker",
                    principalTable: "members",
                    principalColumns: new[] { "project_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "bugs_project_id_fkey",
                    column: x => x.project_id,
                    principalSchema: "bugtracker",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "bugs_project_id_source_report_id_fkey",
                    columns: x => new { x.project_id, x.source_report_id },
                    principalSchema: "bugtracker",
                    principalTable: "reports",
                    principalColumns: new[] { "project_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "attempts",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                bug_id = table.Column<Guid>(type: "uuid", nullable: false),
                submitted_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                links = table.Column<string[]>(type: "bugtracker.nonempty[]", nullable: false),
                reviewer_id = table.Column<Guid>(type: "uuid", nullable: true),
                result = table.Column<AttemptResult>(type: "bugtracker.attempt_result", nullable: true),
                reason = table.Column<string>(type: "bugtracker.nonempty", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                reviewed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("attempts_pkey", x => x.id);
                table.CheckConstraint("attempts_check", "(result IS NULL AND reviewer_id IS NULL AND reviewed_at IS NULL AND reason IS NULL)\r\nOR\r\n(result IS NOT NULL AND reviewer_id IS NOT NULL AND reviewed_at IS NOT NULL\r\n AND ((result = 'accepted' AND reason IS NULL)\r\n      OR (result = 'returned' AND reason IS NOT NULL)))");
                table.CheckConstraint("attempts_check1", "reviewed_at IS NULL OR reviewed_at >= created_at");
                table.CheckConstraint("attempts_links_check", "cardinality(links) BETWEEN 1 AND 20\r\nAND array_ndims(links) = 1\r\nAND array_position(links, NULL::bugtracker.nonempty) IS NULL");
                table.ForeignKey(
                    name: "attempts_project_id_bug_id_fkey",
                    columns: x => new { x.project_id, x.bug_id },
                    principalSchema: "bugtracker",
                    principalTable: "bugs",
                    principalColumns: new[] { "project_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "attempts_project_id_reviewer_id_fkey",
                    columns: x => new { x.project_id, x.reviewer_id },
                    principalSchema: "bugtracker",
                    principalTable: "members",
                    principalColumns: new[] { "project_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "attempts_project_id_submitted_by_id_fkey",
                    columns: x => new { x.project_id, x.submitted_by_id },
                    principalSchema: "bugtracker",
                    principalTable: "members",
                    principalColumns: new[] { "project_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "comments",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                bug_id = table.Column<Guid>(type: "uuid", nullable: false),
                author_id = table.Column<Guid>(type: "uuid", nullable: false),
                text = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                is_pinned = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("comments_pkey", x => x.id);
                table.ForeignKey(
                    name: "comments_project_id_author_id_fkey",
                    columns: x => new { x.project_id, x.author_id },
                    principalSchema: "bugtracker",
                    principalTable: "members",
                    principalColumns: new[] { "project_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "comments_project_id_bug_id_fkey",
                    columns: x => new { x.project_id, x.bug_id },
                    principalSchema: "bugtracker",
                    principalTable: "bugs",
                    principalColumns: new[] { "project_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "history",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                bug_id = table.Column<Guid>(type: "uuid", nullable: false),
                actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                property = table.Column<HistoryProperty>(type: "bugtracker.history_property", nullable: false),
                old_value = table.Column<string>(type: "text", nullable: true),
                new_value = table.Column<string>(type: "text", nullable: true),
                reason = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("history_pkey", x => x.id);
                table.UniqueConstraint("history_bug_id_operation_id_property_key", x => new { x.bug_id, x.operation_id, x.property });
                table.CheckConstraint("history_check", "old_value IS DISTINCT FROM new_value");
                table.CheckConstraint("history_check1", "property NOT IN ('priority', 'deadline')\r\nOR (reason IS NOT NULL AND reason ~ '[^[:space:]]')");
                table.ForeignKey(
                    name: "history_project_id_actor_id_fkey",
                    columns: x => new { x.project_id, x.actor_id },
                    principalSchema: "bugtracker",
                    principalTable: "members",
                    principalColumns: new[] { "project_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "history_project_id_bug_id_fkey",
                    columns: x => new { x.project_id, x.bug_id },
                    principalSchema: "bugtracker",
                    principalTable: "bugs",
                    principalColumns: new[] { "project_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "notifications",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                bug_id = table.Column<Guid>(type: "uuid", nullable: false),
                text = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                is_read = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("notifications_pkey", x => x.id);
                table.ForeignKey(
                    name: "notifications_bug_id_fkey",
                    column: x => x.bug_id,
                    principalSchema: "bugtracker",
                    principalTable: "bugs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "notifications_user_id_fkey",
                    column: x => x.user_id,
                    principalSchema: "bugtracker",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "attachments",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                bug_id = table.Column<Guid>(type: "uuid", nullable: true),
                report_id = table.Column<Guid>(type: "uuid", nullable: true),
                comment_id = table.Column<Guid>(type: "uuid", nullable: true),
                file_name = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                content_type = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                bytes = table.Column<byte[]>(type: "bytea", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("attachments_pkey", x => x.id);
                table.CheckConstraint("attachments_bytes_check", "octet_length(bytes) <= 3145728");
                table.CheckConstraint("attachments_check", "num_nonnulls(bug_id, report_id, comment_id) = 1");
                table.ForeignKey(
                    name: "attachments_bug_id_fkey",
                    column: x => x.bug_id,
                    principalSchema: "bugtracker",
                    principalTable: "bugs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "attachments_comment_id_fkey",
                    column: x => x.comment_id,
                    principalSchema: "bugtracker",
                    principalTable: "comments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "attachments_report_id_fkey",
                    column: x => x.report_id,
                    principalSchema: "bugtracker",
                    principalTable: "reports",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "deliveries",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                notification_id = table.Column<Guid>(type: "uuid", nullable: false),
                channel = table.Column<ChannelType>(type: "bugtracker.channel_type", nullable: false),
                destination = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                status = table.Column<DeliveryStatus>(type: "bugtracker.delivery_status", nullable: false),
                attempts = table.Column<int>(type: "integer", nullable: false),
                next_try_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                last_error = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("deliveries_pkey", x => x.id);
                table.UniqueConstraint("deliveries_notification_id_channel_key", x => new { x.notification_id, x.channel });
                table.CheckConstraint("deliveries_attempts_check", "attempts >= 0");
                table.ForeignKey(
                    name: "deliveries_notification_id_fkey",
                    column: x => x.notification_id,
                    principalSchema: "bugtracker",
                    principalTable: "notifications",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "admin_accounts_normalized_login_key",
            schema: "bugtracker",
            table: "admin_accounts",
            column: "normalized_login",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "attachments_bug_id_idx",
            schema: "bugtracker",
            table: "attachments",
            column: "bug_id");

        migrationBuilder.CreateIndex(
            name: "attachments_comment_id_idx",
            schema: "bugtracker",
            table: "attachments",
            column: "comment_id");

        migrationBuilder.CreateIndex(
            name: "attachments_report_id_idx",
            schema: "bugtracker",
            table: "attachments",
            column: "report_id");

        migrationBuilder.CreateIndex(
            name: "attempts_bug_id_created_at_idx",
            schema: "bugtracker",
            table: "attempts",
            columns: new[] { "bug_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "attempts_bug_id_idx",
            schema: "bugtracker",
            table: "attempts",
            column: "bug_id",
            unique: true,
            filter: "(result IS NULL)");

        migrationBuilder.CreateIndex(
            name: "attempts_project_id_bug_id_idx",
            schema: "bugtracker",
            table: "attempts",
            columns: new[] { "project_id", "bug_id" });

        migrationBuilder.CreateIndex(
            name: "attempts_project_id_reviewer_id_idx",
            schema: "bugtracker",
            table: "attempts",
            columns: new[] { "project_id", "reviewer_id" });

        migrationBuilder.CreateIndex(
            name: "attempts_project_id_submitted_by_id_idx",
            schema: "bugtracker",
            table: "attempts",
            columns: new[] { "project_id", "submitted_by_id" });

        migrationBuilder.CreateIndex(
            name: "bugs_project_id_assignee_id_state_deadline_idx",
            schema: "bugtracker",
            table: "bugs",
            columns: new[] { "project_id", "assignee_id", "state", "deadline" });

        migrationBuilder.CreateIndex(
            name: "bugs_project_id_author_id_idx",
            schema: "bugtracker",
            table: "bugs",
            columns: new[] { "project_id", "author_id" });

        migrationBuilder.CreateIndex(
            name: "bugs_project_id_id_key",
            schema: "bugtracker",
            table: "bugs",
            columns: new[] { "project_id", "id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "bugs_project_id_source_report_id_idx",
            schema: "bugtracker",
            table: "bugs",
            columns: new[] { "project_id", "source_report_id" });

        migrationBuilder.CreateIndex(
            name: "bugs_project_id_state_created_at_idx",
            schema: "bugtracker",
            table: "bugs",
            columns: new[] { "project_id", "state", "created_at" });

        migrationBuilder.CreateIndex(
            name: "bugs_source_report_id_key",
            schema: "bugtracker",
            table: "bugs",
            column: "source_report_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "comments_bug_id_created_at_idx",
            schema: "bugtracker",
            table: "comments",
            columns: new[] { "bug_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "comments_project_id_author_id_idx",
            schema: "bugtracker",
            table: "comments",
            columns: new[] { "project_id", "author_id" });

        migrationBuilder.CreateIndex(
            name: "comments_project_id_bug_id_idx",
            schema: "bugtracker",
            table: "comments",
            columns: new[] { "project_id", "bug_id" });

        migrationBuilder.CreateIndex(
            name: "deliveries_next_try_at_id_idx",
            schema: "bugtracker",
            table: "deliveries",
            columns: new[] { "next_try_at", "id" },
            filter: "(status = ANY (ARRAY['pending'::delivery_status, 'sending'::delivery_status]))");

        migrationBuilder.CreateIndex(
            name: "history_bug_id_created_at_id_idx",
            schema: "bugtracker",
            table: "history",
            columns: new[] { "bug_id", "created_at", "id" });

        migrationBuilder.CreateIndex(
            name: "history_project_id_actor_id_idx",
            schema: "bugtracker",
            table: "history",
            columns: new[] { "project_id", "actor_id" });

        migrationBuilder.CreateIndex(
            name: "history_project_id_bug_id_idx",
            schema: "bugtracker",
            table: "history",
            columns: new[] { "project_id", "bug_id" });

        migrationBuilder.CreateIndex(
            name: "members_project_id_id_key",
            schema: "bugtracker",
            table: "members",
            columns: new[] { "project_id", "id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "members_project_id_user_id_key",
            schema: "bugtracker",
            table: "members",
            columns: new[] { "project_id", "user_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "members_user_id_is_active_idx",
            schema: "bugtracker",
            table: "members",
            columns: new[] { "user_id", "is_active" });

        migrationBuilder.CreateIndex(
            name: "notifications_bug_id_idx",
            schema: "bugtracker",
            table: "notifications",
            column: "bug_id");

        migrationBuilder.CreateIndex(
            name: "notifications_user_id_created_at_id_idx",
            schema: "bugtracker",
            table: "notifications",
            columns: new[] { "user_id", "created_at", "id" });

        migrationBuilder.CreateIndex(
            name: "report_sources_key_hash_key",
            schema: "bugtracker",
            table: "report_sources",
            column: "key_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "report_sources_project_id_id_key",
            schema: "bugtracker",
            table: "report_sources",
            columns: new[] { "project_id", "id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "report_sources_project_id_normalized_name_key",
            schema: "bugtracker",
            table: "report_sources",
            columns: new[] { "project_id", "normalized_name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "reports_external_source_id_external_id_idx",
            schema: "bugtracker",
            table: "reports",
            columns: new[] { "external_source_id", "external_id" },
            unique: true,
            filter: "(external_source_id IS NOT NULL)");

        migrationBuilder.CreateIndex(
            name: "reports_project_id_external_source_id_idx",
            schema: "bugtracker",
            table: "reports",
            columns: new[] { "project_id", "external_source_id" });

        migrationBuilder.CreateIndex(
            name: "reports_project_id_handler_id_idx",
            schema: "bugtracker",
            table: "reports",
            columns: new[] { "project_id", "handler_id" });

        migrationBuilder.CreateIndex(
            name: "reports_project_id_id_key",
            schema: "bugtracker",
            table: "reports",
            columns: new[] { "project_id", "id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "reports_project_id_sender_id_idx",
            schema: "bugtracker",
            table: "reports",
            columns: new[] { "project_id", "sender_id" });

        migrationBuilder.CreateIndex(
            name: "reports_project_id_state_created_at_idx",
            schema: "bugtracker",
            table: "reports",
            columns: new[] { "project_id", "state", "created_at" });

        migrationBuilder.CreateIndex(
            name: "users_normalized_login_key",
            schema: "bugtracker",
            table: "users",
            column: "normalized_login",
            unique: true);
        
        
        migrationBuilder.Sql("""
            GRANT USAGE ON SCHEMA bugtracker TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.admin_accounts TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.admin_channels TO bugtracker_service;
            GRANT INSERT(admin_id) ON TABLE bugtracker.admin_channels TO bugtracker_service;
            GRANT INSERT(channel) ON TABLE bugtracker.admin_channels TO bugtracker_service;
            GRANT INSERT(destination),UPDATE(destination) ON TABLE bugtracker.admin_channels TO bugtracker_service;
            GRANT INSERT(enabled),UPDATE(enabled) ON TABLE bugtracker.admin_channels TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.attachments TO bugtracker_service;
            GRANT INSERT(bug_id) ON TABLE bugtracker.attachments TO bugtracker_service;
            GRANT INSERT(report_id) ON TABLE bugtracker.attachments TO bugtracker_service;
            GRANT INSERT(comment_id) ON TABLE bugtracker.attachments TO bugtracker_service;
            GRANT INSERT(file_name) ON TABLE bugtracker.attachments TO bugtracker_service;
            GRANT INSERT(content_type) ON TABLE bugtracker.attachments TO bugtracker_service;
            GRANT INSERT(bytes) ON TABLE bugtracker.attachments TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.attempts TO bugtracker_service;
            GRANT INSERT(project_id) ON TABLE bugtracker.attempts TO bugtracker_service;
            GRANT INSERT(bug_id) ON TABLE bugtracker.attempts TO bugtracker_service;
            GRANT INSERT(submitted_by_id) ON TABLE bugtracker.attempts TO bugtracker_service;
            GRANT INSERT(links) ON TABLE bugtracker.attempts TO bugtracker_service;
            GRANT INSERT(reviewer_id),UPDATE(reviewer_id) ON TABLE bugtracker.attempts TO bugtracker_service;
            GRANT INSERT(result),UPDATE(result) ON TABLE bugtracker.attempts TO bugtracker_service;
            GRANT INSERT(reason),UPDATE(reason) ON TABLE bugtracker.attempts TO bugtracker_service;
            GRANT INSERT(created_at) ON TABLE bugtracker.attempts TO bugtracker_service;
            GRANT INSERT(reviewed_at),UPDATE(reviewed_at) ON TABLE bugtracker.attempts TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT INSERT(project_id) ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT INSERT(author_id) ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT INSERT(source_report_id) ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT INSERT(assignee_id),UPDATE(assignee_id) ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT INSERT(title) ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT INSERT(description) ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT INSERT(reproduction_steps) ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT INSERT(priority),UPDATE(priority) ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT INSERT(state),UPDATE(state) ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT INSERT(deadline),UPDATE(deadline) ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT INSERT(release_url),UPDATE(release_url) ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT INSERT(created_at) ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT INSERT(version),UPDATE(version) ON TABLE bugtracker.bugs TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.channels TO bugtracker_service;
            GRANT INSERT(user_id) ON TABLE bugtracker.channels TO bugtracker_service;
            GRANT INSERT(channel) ON TABLE bugtracker.channels TO bugtracker_service;
            GRANT INSERT(destination),UPDATE(destination) ON TABLE bugtracker.channels TO bugtracker_service;
            GRANT INSERT(enabled),UPDATE(enabled) ON TABLE bugtracker.channels TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.comments TO bugtracker_service;
            GRANT INSERT(project_id) ON TABLE bugtracker.comments TO bugtracker_service;
            GRANT INSERT(bug_id) ON TABLE bugtracker.comments TO bugtracker_service;
            GRANT INSERT(author_id) ON TABLE bugtracker.comments TO bugtracker_service;
            GRANT INSERT(text) ON TABLE bugtracker.comments TO bugtracker_service;
            GRANT INSERT(is_pinned),UPDATE(is_pinned) ON TABLE bugtracker.comments TO bugtracker_service;
            GRANT INSERT(created_at) ON TABLE bugtracker.comments TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.deliveries TO bugtracker_service;
            GRANT INSERT(notification_id) ON TABLE bugtracker.deliveries TO bugtracker_service;
            GRANT INSERT(channel) ON TABLE bugtracker.deliveries TO bugtracker_service;
            GRANT INSERT(destination) ON TABLE bugtracker.deliveries TO bugtracker_service;
            GRANT INSERT(status),UPDATE(status) ON TABLE bugtracker.deliveries TO bugtracker_service;
            GRANT INSERT(attempts),UPDATE(attempts) ON TABLE bugtracker.deliveries TO bugtracker_service;
            GRANT INSERT(next_try_at),UPDATE(next_try_at) ON TABLE bugtracker.deliveries TO bugtracker_service;
            GRANT INSERT(last_error),UPDATE(last_error) ON TABLE bugtracker.deliveries TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.history TO bugtracker_service;
            GRANT INSERT(project_id) ON TABLE bugtracker.history TO bugtracker_service;
            GRANT INSERT(bug_id) ON TABLE bugtracker.history TO bugtracker_service;
            GRANT INSERT(actor_id) ON TABLE bugtracker.history TO bugtracker_service;
            GRANT INSERT(operation_id) ON TABLE bugtracker.history TO bugtracker_service;
            GRANT INSERT(property) ON TABLE bugtracker.history TO bugtracker_service;
            GRANT INSERT(old_value) ON TABLE bugtracker.history TO bugtracker_service;
            GRANT INSERT(new_value) ON TABLE bugtracker.history TO bugtracker_service;
            GRANT INSERT(reason) ON TABLE bugtracker.history TO bugtracker_service;
            GRANT INSERT(created_at) ON TABLE bugtracker.history TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.members TO bugtracker_service;
            GRANT INSERT(project_id) ON TABLE bugtracker.members TO bugtracker_service;
            GRANT INSERT(user_id) ON TABLE bugtracker.members TO bugtracker_service;
            GRANT INSERT(roles),UPDATE(roles) ON TABLE bugtracker.members TO bugtracker_service;
            GRANT INSERT(is_active),UPDATE(is_active) ON TABLE bugtracker.members TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.notifications TO bugtracker_service;
            GRANT INSERT(user_id) ON TABLE bugtracker.notifications TO bugtracker_service;
            GRANT INSERT(bug_id) ON TABLE bugtracker.notifications TO bugtracker_service;
            GRANT INSERT(text) ON TABLE bugtracker.notifications TO bugtracker_service;
            GRANT INSERT(is_read),UPDATE(is_read) ON TABLE bugtracker.notifications TO bugtracker_service;
            GRANT INSERT(created_at) ON TABLE bugtracker.notifications TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.projects TO bugtracker_service;
            GRANT INSERT(name),UPDATE(name) ON TABLE bugtracker.projects TO bugtracker_service;
            GRANT INSERT(description),UPDATE(description) ON TABLE bugtracker.projects TO bugtracker_service;
            GRANT INSERT(repository_url),UPDATE(repository_url) ON TABLE bugtracker.projects TO bugtracker_service;
            GRANT INSERT(is_archived),UPDATE(is_archived) ON TABLE bugtracker.projects TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.report_sources TO bugtracker_service;
            GRANT INSERT(project_id) ON TABLE bugtracker.report_sources TO bugtracker_service;
            GRANT INSERT(name) ON TABLE bugtracker.report_sources TO bugtracker_service;
            GRANT INSERT(key_hash),UPDATE(key_hash) ON TABLE bugtracker.report_sources TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.reports TO bugtracker_service;
            GRANT INSERT(project_id) ON TABLE bugtracker.reports TO bugtracker_service;
            GRANT INSERT(sender_id) ON TABLE bugtracker.reports TO bugtracker_service;
            GRANT INSERT(external_source_id) ON TABLE bugtracker.reports TO bugtracker_service;
            GRANT INSERT(external_id) ON TABLE bugtracker.reports TO bugtracker_service;
            GRANT INSERT(content) ON TABLE bugtracker.reports TO bugtracker_service;
            GRANT INSERT(state),UPDATE(state) ON TABLE bugtracker.reports TO bugtracker_service;
            GRANT INSERT(handler_id),UPDATE(handler_id) ON TABLE bugtracker.reports TO bugtracker_service;
            GRANT INSERT(explanation),UPDATE(explanation) ON TABLE bugtracker.reports TO bugtracker_service;
            GRANT INSERT(created_at) ON TABLE bugtracker.reports TO bugtracker_service;
            GRANT INSERT(version),UPDATE(version) ON TABLE bugtracker.reports TO bugtracker_service;
            GRANT SELECT ON TABLE bugtracker.users TO bugtracker_service;
            GRANT INSERT(login) ON TABLE bugtracker.users TO bugtracker_service;
            GRANT INSERT(display_name) ON TABLE bugtracker.users TO bugtracker_service;
            GRANT INSERT(password_hash),UPDATE(password_hash) ON TABLE bugtracker.users TO bugtracker_service;
            ALTER DEFAULT PRIVILEGES FOR ROLE bugtracker_owner IN SCHEMA bugtracker GRANT SELECT ON TABLES TO bugtracker_service;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
                             ALTER DEFAULT PRIVILEGES FOR ROLE bugtracker_owner IN SCHEMA bugtracker
                                 REVOKE SELECT ON TABLES FROM bugtracker_service;
                             REVOKE USAGE ON SCHEMA bugtracker FROM bugtracker_service;
                             """);
        
        migrationBuilder.DropTable(
            name: "admin_channels",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "attachments",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "attempts",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "channels",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "deliveries",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "history",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "admin_accounts",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "comments",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "notifications",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "bugs",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "reports",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "report_sources",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "members",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "projects",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "users",
            schema: "bugtracker");
        
        migrationBuilder.Sql("DROP DOMAIN bugtracker.nonempty;");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:Enum:bugtracker.attempt_result", "accepted,returned")
            .OldAnnotation("Npgsql:Enum:bugtracker.bug_priority", "low,medium,high")
            .OldAnnotation("Npgsql:Enum:bugtracker.bug_state", "waiting,in_work,on_review,closed")
            .OldAnnotation("Npgsql:Enum:bugtracker.channel_type", "vk,telegram,gmail,max")
            .OldAnnotation("Npgsql:Enum:bugtracker.delivery_status", "pending,sending,sent,failed")
            .OldAnnotation("Npgsql:Enum:bugtracker.history_property", "state,assignee,priority,deadline,release_url")
            .OldAnnotation("Npgsql:Enum:bugtracker.report_state", "not_processed,in_processing,processed");
    }
}
