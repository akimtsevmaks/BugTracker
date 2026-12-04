using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tracker.Data.Migrations;

/// <inheritdoc />
public partial class _20261204164614_GrantMigrationHistoryRead : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
                             GRANT SELECT ON TABLE bugtracker."__EFMigrationsHistory" TO bugtracker_service;
                             """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
                             REVOKE SELECT ON TABLE bugtracker."__EFMigrationsHistory" FROM bugtracker_service;
                             """);
    }
}
