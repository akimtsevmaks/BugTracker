using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tracker.Data.Migrations;

/// <inheritdoc />
public partial class _20261206124226_MaxIdiNahui : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
                             CREATE TYPE bugtracker.channel_type_new AS ENUM ('telegram', 'gmail');

                             ALTER TABLE bugtracker.admin_channels
                                 ALTER COLUMN channel TYPE bugtracker.channel_type_new
                                 USING (channel::text::bugtracker.channel_type_new);

                             ALTER TABLE bugtracker.channels
                                 ALTER COLUMN channel TYPE bugtracker.channel_type_new
                                 USING (channel::text::bugtracker.channel_type_new);

                             ALTER TABLE bugtracker.deliveries
                                 ALTER COLUMN channel TYPE bugtracker.channel_type_new
                                 USING (channel::text::bugtracker.channel_type_new);

                             DROP TYPE bugtracker.channel_type;
                             ALTER TYPE bugtracker.channel_type_new RENAME TO channel_type;
                             """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        const string annotation = "Npgsql:Enum:bugtracker.channel_type";
        var previousModel = new _20261204164614_GrantMigrationHistoryRead().TargetModel;
        
        migrationBuilder.AlterDatabase()
            .Annotation(annotation, previousModel.GetAnnotation(annotation).Value)
            .OldAnnotation(annotation, "telegram,gmail");
    }
}
