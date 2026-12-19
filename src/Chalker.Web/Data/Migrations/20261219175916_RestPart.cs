using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261219175916_RestPart : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_times",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_warmup",
            table: "session_parts");

        migrationBuilder.AddColumn<short>(
            name: "rest_seconds",
            table: "session_parts",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts",
            sql: "(type not in ('strength', 'rest') or description is null) and (type <> 'free_form' or description is not null) and (description is null or char_length(description) between 1 and 2000)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_rest",
            table: "session_parts",
            sql: "(type = 'rest') = (rest_seconds is not null) and (rest_seconds is null or rest_seconds between 5 and 1800)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_times",
            table: "session_parts",
            sql: "times between 1 and 10 and (type not in ('free_form', 'rest') or times = 1)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts",
            sql: "type in ('free_form', 'amrap', 'for_time', 'emom', 'strength', 'accessory', 'rest')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_warmup",
            table: "session_parts",
            sql: "type not in ('free_form', 'rest') or not is_warmup");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_rest",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_times",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_warmup",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "rest_seconds",
            table: "session_parts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts",
            sql: "(type <> 'strength' or description is null) and (type <> 'free_form' or description is not null) and (description is null or char_length(description) between 1 and 2000)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_times",
            table: "session_parts",
            sql: "times between 1 and 10 and (type <> 'free_form' or times = 1)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts",
            sql: "type in ('free_form', 'amrap', 'for_time', 'emom', 'strength', 'accessory')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_warmup",
            table: "session_parts",
            sql: "type <> 'free_form' or not is_warmup");
    }
}
