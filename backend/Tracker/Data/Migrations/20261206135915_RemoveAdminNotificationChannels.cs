using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Tracker.Data.Enums;

#nullable disable

namespace Tracker.Data.Migrations;

/// <inheritdoc />
public partial class _20261206135915_RemoveAdminNotificationChannels : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "admin_channels",
            schema: "bugtracker");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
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
        
        migrationBuilder.Sql("""
                             GRANT SELECT,
                                   INSERT (admin_id, channel, destination, enabled),
                                   UPDATE (destination, enabled)
                             ON TABLE bugtracker.admin_channels TO bugtracker_service;
                             """);
    }
}
