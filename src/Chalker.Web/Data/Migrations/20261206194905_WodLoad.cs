using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206194905_WodLoad : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_emom",
            table: "session_parts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_emom",
            table: "session_parts",
            sql: "(type = 'emom') = (interval_seconds is not null and interval_count is not null and intervals_completed is not null) and (type in ('emom', 'amrap', 'for_time') or load_kg is null) and (load_kg is null or (load_kg > 0 and load_kg <= 500)) and (type <> 'emom' or (interval_seconds between 10 and 600 and interval_count between 1 and 120 and intervals_completed between 0 and interval_count))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_emom",
            table: "session_parts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_emom",
            table: "session_parts",
            sql: "(type = 'emom') = (interval_seconds is not null and interval_count is not null and intervals_completed is not null) and (type = 'emom' or load_kg is null) and (type <> 'emom' or (interval_seconds between 10 and 600 and interval_count between 1 and 120 and intervals_completed between 0 and interval_count and (load_kg is null or (load_kg > 0 and load_kg <= 500))))");
    }
}
