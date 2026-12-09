using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tracker.Data.Migrations;

/// <inheritdoc />
public partial class _20261208210134_AccountLifecycleAndDomainModel : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "bugs_project_id_source_report_id_idx",
            schema: "bugtracker",
            table: "bugs");

        migrationBuilder.DropIndex(
            name: "bugs_source_report_id_key",
            schema: "bugtracker",
            table: "bugs");

        migrationBuilder.AddColumn<bool>(
            name: "is_active",
            schema: "bugtracker",
            table: "users",
            type: "boolean",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "registered_at",
            schema: "bugtracker",
            table: "users",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "now()");

        migrationBuilder.Sql("""
            UPDATE bugtracker.reports
            SET reproduction_steps = 'Шаги воспроизведения не были указаны'
            WHERE reproduction_steps IS NULL;
            UPDATE bugtracker.reports
            SET content = 'Описание не было указано'
            WHERE content !~ '[^[:space:]]';
            """);

        migrationBuilder.AlterColumn<string>(
            name: "reproduction_steps",
            schema: "bugtracker",
            table: "reports",
            type: "bugtracker.nonempty",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "bugtracker.nonempty",
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "content",
            schema: "bugtracker",
            table: "reports",
            type: "bugtracker.nonempty",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "text");

        migrationBuilder.AddColumn<DateTime>(
            name: "registered_at",
            schema: "bugtracker",
            table: "admin_accounts",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "now()");

        migrationBuilder.CreateTable(
            name: "user_photos",
            schema: "bugtracker",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                bytes = table.Column<byte[]>(type: "bytea", nullable: false),
                content_type = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("user_photos_pkey", x => x.user_id);
                table.CheckConstraint("user_photos_bytes_check", "octet_length(bytes) BETWEEN 1 AND 3145728");
                table.CheckConstraint("user_photos_content_type_check", "content_type IN ('image/png', 'image/jpeg')");
                table.ForeignKey(
                    name: "user_photos_user_id_fkey",
                    column: x => x.user_id,
                    principalSchema: "bugtracker",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "bugs_source_report_id_key",
            schema: "bugtracker",
            table: "bugs",
            columns: new[] { "project_id", "source_report_id" },
            unique: true);

        migrationBuilder.Sql("""
            UPDATE bugtracker.users
            SET registered_at = COALESCE(uuid_extract_timestamp(id), registered_at);
            UPDATE bugtracker.admin_accounts
            SET registered_at = COALESCE(uuid_extract_timestamp(id), registered_at);
            GRANT UPDATE (is_active) ON bugtracker.users TO bugtracker_service;
            GRANT SELECT, INSERT, UPDATE, DELETE ON bugtracker.user_photos TO bugtracker_service;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "user_photos",
            schema: "bugtracker");

        migrationBuilder.DropIndex(
            name: "bugs_source_report_id_key",
            schema: "bugtracker",
            table: "bugs");

        migrationBuilder.DropColumn(
            name: "is_active",
            schema: "bugtracker",
            table: "users");

        migrationBuilder.DropColumn(
            name: "registered_at",
            schema: "bugtracker",
            table: "users");

        migrationBuilder.DropColumn(
            name: "registered_at",
            schema: "bugtracker",
            table: "admin_accounts");

        migrationBuilder.AlterColumn<string>(
            name: "reproduction_steps",
            schema: "bugtracker",
            table: "reports",
            type: "bugtracker.nonempty",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "bugtracker.nonempty");

        migrationBuilder.AlterColumn<string>(
            name: "content",
            schema: "bugtracker",
            table: "reports",
            type: "text",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "bugtracker.nonempty");

        migrationBuilder.CreateIndex(
            name: "bugs_project_id_source_report_id_idx",
            schema: "bugtracker",
            table: "bugs",
            columns: new[] { "project_id", "source_report_id" });

        migrationBuilder.CreateIndex(
            name: "bugs_source_report_id_key",
            schema: "bugtracker",
            table: "bugs",
            column: "source_report_id",
            unique: true);
    }
}