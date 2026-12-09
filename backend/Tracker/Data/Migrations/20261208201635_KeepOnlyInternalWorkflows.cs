using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tracker.Data.Migrations;

/// <inheritdoc />
public partial class _20261208201635_KeepOnlyInternalWorkflows : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "reports_project_id_external_source_id_fkey",
            schema: "bugtracker",
            table: "reports");

        migrationBuilder.DropTable(
            name: "channels",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "deliveries",
            schema: "bugtracker");

        migrationBuilder.DropTable(
            name: "report_sources",
            schema: "bugtracker");

        migrationBuilder.DropIndex(
            name: "reports_external_source_id_external_id_idx",
            schema: "bugtracker",
            table: "reports");

        migrationBuilder.DropIndex(
            name: "reports_project_id_external_source_id_idx",
            schema: "bugtracker",
            table: "reports");

        migrationBuilder.DropCheckConstraint(
            name: "reports_check",
            schema: "bugtracker",
            table: "reports");

        migrationBuilder.DropColumn(
            name: "external_id",
            schema: "bugtracker",
            table: "reports");

        migrationBuilder.DropColumn(
            name: "external_source_id",
            schema: "bugtracker",
            table: "reports");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:bugtracker.attempt_result", "accepted,returned")
            .Annotation("Npgsql:Enum:bugtracker.bug_priority", "low,medium,high")
            .Annotation("Npgsql:Enum:bugtracker.bug_state", "waiting,in_work,on_review,closed")
            .Annotation("Npgsql:Enum:bugtracker.history_property", "state,assignee,priority,deadline,release_url")
            .Annotation("Npgsql:Enum:bugtracker.report_state", "not_processed,in_processing,processed")
            .OldAnnotation("Npgsql:Enum:bugtracker.attempt_result", "accepted,returned")
            .OldAnnotation("Npgsql:Enum:bugtracker.bug_priority", "low,medium,high")
            .OldAnnotation("Npgsql:Enum:bugtracker.bug_state", "waiting,in_work,on_review,closed")
            .OldAnnotation("Npgsql:Enum:bugtracker.channel_type", "telegram,gmail")
            .OldAnnotation("Npgsql:Enum:bugtracker.delivery_status", "pending,sending,sent,failed")
            .OldAnnotation("Npgsql:Enum:bugtracker.history_property", "state,assignee,priority,deadline,release_url")
            .OldAnnotation("Npgsql:Enum:bugtracker.report_state", "not_processed,in_processing,processed");

        migrationBuilder.AlterColumn<Guid>(
            name: "sender_id",
            schema: "bugtracker",
            table: "reports",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:bugtracker.attempt_result", "accepted,returned")
            .Annotation("Npgsql:Enum:bugtracker.bug_priority", "low,medium,high")
            .Annotation("Npgsql:Enum:bugtracker.bug_state", "waiting,in_work,on_review,closed")
            .Annotation("Npgsql:Enum:bugtracker.channel_type", "telegram,gmail")
            .Annotation("Npgsql:Enum:bugtracker.delivery_status", "pending,sending,sent,failed")
            .Annotation("Npgsql:Enum:bugtracker.history_property", "state,assignee,priority,deadline,release_url")
            .Annotation("Npgsql:Enum:bugtracker.report_state", "not_processed,in_processing,processed")
            .OldAnnotation("Npgsql:Enum:bugtracker.attempt_result", "accepted,returned")
            .OldAnnotation("Npgsql:Enum:bugtracker.bug_priority", "low,medium,high")
            .OldAnnotation("Npgsql:Enum:bugtracker.bug_state", "waiting,in_work,on_review,closed")
            .OldAnnotation("Npgsql:Enum:bugtracker.history_property", "state,assignee,priority,deadline,release_url")
            .OldAnnotation("Npgsql:Enum:bugtracker.report_state", "not_processed,in_processing,processed");

        migrationBuilder.AlterColumn<Guid>(
            name: "sender_id",
            schema: "bugtracker",
            table: "reports",
            type: "uuid",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uuid");

        migrationBuilder.AddColumn<string>(
            name: "external_id",
            schema: "bugtracker",
            table: "reports",
            type: "bugtracker.nonempty",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "external_source_id",
            schema: "bugtracker",
            table: "reports",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "channels",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                destination = table.Column<string>(type: "text", nullable: false),
                enabled = table.Column<bool>(type: "boolean", nullable: false),
                channel = table.Column<int>(type: "bugtracker.channel_type", nullable: false)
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
            name: "deliveries",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                notification_id = table.Column<Guid>(type: "uuid", nullable: false),
                attempts = table.Column<int>(type: "integer", nullable: false),
                channel = table.Column<int>(type: "bugtracker.channel_type", nullable: false),
                destination = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                last_error = table.Column<string>(type: "text", nullable: true),
                next_try_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                status = table.Column<int>(type: "bugtracker.delivery_status", nullable: false)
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

        migrationBuilder.CreateTable(
            name: "report_sources",
            schema: "bugtracker",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                key_hash = table.Column<string>(type: "text", nullable: true),
                name = table.Column<string>(type: "bugtracker.nonempty", nullable: false),
                normalized_name = table.Column<string>(type: "text", nullable: true, computedColumnSql: "lower(btrim((name)::text))", stored: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("report_sources_pkey", x => x.id);
                table.UniqueConstraint("report_sources_project_id_id_key", x => new { x.project_id, x.id });
                table.ForeignKey(
                    name: "report_sources_project_id_fkey",
                    column: x => x.project_id,
                    principalSchema: "bugtracker",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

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

        migrationBuilder.AddCheckConstraint(
            name: "reports_check",
            schema: "bugtracker",
            table: "reports",
            sql: "(sender_id IS NOT NULL AND external_source_id IS NULL AND external_id IS NULL)\r\nOR (sender_id IS NULL AND external_source_id IS NOT NULL AND external_id IS NOT NULL)");

        migrationBuilder.CreateIndex(
            name: "deliveries_next_try_at_id_idx",
            schema: "bugtracker",
            table: "deliveries",
            columns: new[] { "next_try_at", "id" },
            filter: "(status = ANY (ARRAY['pending'::delivery_status, 'sending'::delivery_status]))");

        migrationBuilder.CreateIndex(
            name: "report_sources_key_hash_key",
            schema: "bugtracker",
            table: "report_sources",
            column: "key_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "report_sources_project_id_normalized_name_key",
            schema: "bugtracker",
            table: "report_sources",
            columns: new[] { "project_id", "normalized_name" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "reports_project_id_external_source_id_fkey",
            schema: "bugtracker",
            table: "reports",
            columns: new[] { "project_id", "external_source_id" },
            principalSchema: "bugtracker",
            principalTable: "report_sources",
            principalColumns: new[] { "project_id", "id" },
            onDelete: ReferentialAction.Restrict);
    }
}
