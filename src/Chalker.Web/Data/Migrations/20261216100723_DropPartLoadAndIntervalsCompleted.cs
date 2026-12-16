using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261216100723_DropPartLoadAndIntervalsCompleted : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // #523, contract step (ADR 0003) of #520 and #522: both columns go with whatever a rolled-back release wrote in them.
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_emom",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "intervals_completed",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "load_kg",
            table: "session_parts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_emom",
            table: "session_parts",
            sql: "(type = 'emom') = (interval_seconds is not null and interval_count is not null) and (type <> 'emom' or (interval_seconds between 10 and 600 and interval_count between 1 and 120))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_emom",
            table: "session_parts");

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

        // The previous release reads every interval of a saved EMOM as held; no part load is restored.
        migrationBuilder.Sql("update session_parts set intervals_completed = interval_count where type = 'emom';");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_emom",
            table: "session_parts",
            sql: "(type = 'emom') = (interval_seconds is not null and interval_count is not null and intervals_completed is not null) and (type in ('emom', 'amrap', 'for_time', 'accessory') or load_kg is null) and (load_kg is null or (load_kg > 0 and load_kg <= 500)) and (type <> 'emom' or (interval_seconds between 10 and 600 and interval_count between 1 and 120 and intervals_completed between 0 and interval_count))");
    }
}
