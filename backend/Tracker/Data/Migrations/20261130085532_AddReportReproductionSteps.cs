using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tracker.Data.Migrations;

/// <inheritdoc />
public partial class _20261130085532_AddReportReproductionSteps : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "reproduction_steps",
            schema: "bugtracker",
            table: "reports",
            type: "bugtracker.nonempty",
            nullable: true);
        
        migrationBuilder.Sql("""
                             GRANT INSERT (reproduction_steps) ON TABLE bugtracker.reports TO bugtracker_service;
                             """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "reproduction_steps",
            schema: "bugtracker",
            table: "reports");
    }
}
