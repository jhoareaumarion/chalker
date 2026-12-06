using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206114827_AddForTimeParts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts");

        migrationBuilder.AddColumn<string>(
            name: "outcome",
            table: "session_parts",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "reps_at_cap",
            table: "session_parts",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "time_cap_seconds",
            table: "session_parts",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "time_seconds",
            table: "session_parts",
            type: "integer",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_for_time",
            table: "session_parts",
            sql: "(type = 'for_time') = (outcome is not null) and (type = 'for_time' or (time_cap_seconds is null and time_seconds is null and reps_at_cap is null)) and (type <> 'for_time' or ((time_cap_seconds is null or time_cap_seconds between 1 and 7200) and ((outcome = 'finished' and time_seconds between 1 and 35999 and reps_at_cap is null and (time_cap_seconds is null or time_seconds <= time_cap_seconds)) or (outcome = 'capped' and time_cap_seconds is not null and time_seconds is null and reps_at_cap >= 0))))");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts",
            sql: "type in ('free_form', 'amrap', 'for_time')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_for_time",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "outcome",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "reps_at_cap",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "time_cap_seconds",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "time_seconds",
            table: "session_parts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts",
            sql: "type in ('free_form', 'amrap')");
    }
}
