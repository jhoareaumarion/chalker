using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207055240_AccessoryPart : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_emom",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_emom",
            table: "session_parts",
            sql: "(type = 'emom') = (interval_seconds is not null and interval_count is not null and intervals_completed is not null) and (type in ('emom', 'amrap', 'for_time', 'accessory') or load_kg is null) and (load_kg is null or (load_kg > 0 and load_kg <= 500)) and (type <> 'emom' or (interval_seconds between 10 and 600 and interval_count between 1 and 120 and intervals_completed between 0 and interval_count))");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts",
            sql: "type in ('free_form', 'amrap', 'for_time', 'emom', 'strength', 'accessory')");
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

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_emom",
            table: "session_parts",
            sql: "(type = 'emom') = (interval_seconds is not null and interval_count is not null and intervals_completed is not null) and (type in ('emom', 'amrap', 'for_time') or load_kg is null) and (load_kg is null or (load_kg > 0 and load_kg <= 500)) and (type <> 'emom' or (interval_seconds between 10 and 600 and interval_count between 1 and 120 and intervals_completed between 0 and interval_count))");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts",
            sql: "type in ('free_form', 'amrap', 'for_time', 'emom', 'strength')");
    }
}
