using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tracker.Data.Migrations;

/// <inheritdoc />
public partial class _20261130084043_UpdateTableConstraints : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "reports_project_id_id_key",
            schema: "bugtracker",
            table: "reports");

        migrationBuilder.DropIndex(
            name: "report_sources_project_id_id_key",
            schema: "bugtracker",
            table: "report_sources");

        migrationBuilder.DropIndex(
            name: "members_project_id_id_key",
            schema: "bugtracker",
            table: "members");

        migrationBuilder.DropIndex(
            name: "bugs_project_id_id_key",
            schema: "bugtracker",
            table: "bugs");
        
        migrationBuilder.Sql("""
                             ALTER TABLE bugtracker.reports
                                 RENAME CONSTRAINT "AK_reports_project_id_id" TO reports_project_id_id_key;
                             ALTER TABLE bugtracker.report_sources
                                 RENAME CONSTRAINT "AK_report_sources_project_id_id" TO report_sources_project_id_id_key;
                             ALTER TABLE bugtracker.members
                                 RENAME CONSTRAINT "AK_members_project_id_id" TO members_project_id_id_key;
                             ALTER TABLE bugtracker.bugs
                                 RENAME CONSTRAINT "AK_bugs_project_id_id" TO bugs_project_id_id_key;

                             CREATE UNIQUE INDEX admin_accounts_singleton_idx
                                 ON bugtracker.admin_accounts ((1));
                             """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
                             DROP INDEX bugtracker.admin_accounts_singleton_idx;

                             ALTER TABLE bugtracker.reports
                                 RENAME CONSTRAINT reports_project_id_id_key TO "AK_reports_project_id_id";
                             ALTER TABLE bugtracker.report_sources
                                 RENAME CONSTRAINT report_sources_project_id_id_key TO "AK_report_sources_project_id_id";
                             ALTER TABLE bugtracker.members
                                 RENAME CONSTRAINT members_project_id_id_key TO "AK_members_project_id_id";
                             ALTER TABLE bugtracker.bugs
                                 RENAME CONSTRAINT bugs_project_id_id_key TO "AK_bugs_project_id_id";
                             """);

        migrationBuilder.CreateIndex(
            name: "reports_project_id_id_key",
            schema: "bugtracker",
            table: "reports",
            columns: new[] { "project_id", "id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "report_sources_project_id_id_key",
            schema: "bugtracker",
            table: "report_sources",
            columns: new[] { "project_id", "id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "members_project_id_id_key",
            schema: "bugtracker",
            table: "members",
            columns: new[] { "project_id", "id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "bugs_project_id_id_key",
            schema: "bugtracker",
            table: "bugs",
            columns: new[] { "project_id", "id" },
            unique: true);
    }
}
