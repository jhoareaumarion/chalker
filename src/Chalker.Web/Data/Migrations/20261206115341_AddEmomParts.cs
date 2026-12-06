using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206115341_AddEmomParts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts");

        migrationBuilder.AddColumn<int>(
            name: "interval_count",
            table: "session_parts",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "interval_seconds",
            table: "session_parts",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "intervals_completed",
            table: "session_parts",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "load_kg",
            table: "session_parts",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_emom",
            table: "session_parts",
            sql: "(type = 'emom') = (interval_seconds is not null and interval_count is not null and intervals_completed is not null) and (type = 'emom' or load_kg is null) and (type <> 'emom' or (interval_seconds between 10 and 600 and interval_count between 1 and 120 and intervals_completed between 0 and interval_count and (load_kg is null or (load_kg > 0 and load_kg <= 500))))");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts",
            sql: "type in ('free_form', 'amrap', 'for_time', 'emom')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_emom",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "interval_count",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "interval_seconds",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "intervals_completed",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "load_kg",
            table: "session_parts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts",
            sql: "type in ('free_form', 'amrap', 'for_time')");
    }
}
