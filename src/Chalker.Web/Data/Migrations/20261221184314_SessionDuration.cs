using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261221184314_SessionDuration : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "duration_seconds",
            table: "sessions",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "duration_source",
            table: "sessions",
            type: "character varying(5)",
            maxLength: 5,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_sessions_duration",
            table: "sessions",
            sql: "(duration_seconds is null and duration_source is null) or (duration_seconds between 1 and 86400 and duration_source in ('run', 'typed') and not is_planned)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_sessions_duration",
            table: "sessions");

        migrationBuilder.DropColumn(
            name: "duration_seconds",
            table: "sessions");

        migrationBuilder.DropColumn(
            name: "duration_source",
            table: "sessions");
    }
}
