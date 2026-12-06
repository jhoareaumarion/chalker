using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206114229_AddAmrapParts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts");

        migrationBuilder.AddColumn<int>(
            name: "duration_seconds",
            table: "session_parts",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "extra_reps",
            table: "session_parts",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "rounds",
            table: "session_parts",
            type: "integer",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_amrap",
            table: "session_parts",
            sql: "(type = 'amrap') = (duration_seconds is not null and rounds is not null and extra_reps is not null) and (type <> 'amrap' or (duration_seconds between 1 and 7200 and rounds >= 0 and extra_reps >= 0 and rounds + extra_reps > 0))");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts",
            sql: "char_length(description) between 1 and 2000");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts",
            sql: "type in ('free_form', 'amrap')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_amrap",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "duration_seconds",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "extra_reps",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "rounds",
            table: "session_parts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts",
            sql: "type <> 'free_form' or char_length(description) between 1 and 2000");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts",
            sql: "type in ('free_form')");
    }
}
