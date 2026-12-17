using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261217132737_PlannedWodScores : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_amrap",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_for_time",
            table: "session_parts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_amrap",
            table: "session_parts",
            sql: "(type = 'amrap') = (duration_seconds is not null) and (type = 'amrap' or (rounds is null and extra_reps is null)) and (type <> 'amrap' or (duration_seconds between 1 and 7200 and ((rounds is null and extra_reps is null and last_round_reps is null) or (rounds is not null and extra_reps is not null and rounds >= 0 and extra_reps >= 0 and rounds + extra_reps > 0))))");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_for_time",
            table: "session_parts",
            sql: "(type = 'for_time' or (outcome is null and time_cap_seconds is null and time_seconds is null and reps_at_cap is null)) and (type <> 'for_time' or ((time_cap_seconds is null or time_cap_seconds between 1 and 7200) and ((outcome is null and time_seconds is null and reps_at_cap is null) or (outcome is not null and outcome = 'finished' and time_seconds is not null and time_seconds between 1 and 35999 and reps_at_cap is null and (time_cap_seconds is null or time_seconds <= time_cap_seconds)) or (outcome is not null and outcome = 'capped' and time_cap_seconds is not null and time_seconds is null and reps_at_cap is not null and reps_at_cap >= 0))))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_amrap",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_for_time",
            table: "session_parts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_amrap",
            table: "session_parts",
            sql: "(type = 'amrap') = (duration_seconds is not null and rounds is not null and extra_reps is not null) and (type <> 'amrap' or (duration_seconds between 1 and 7200 and rounds >= 0 and extra_reps >= 0 and rounds + extra_reps > 0))");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_for_time",
            table: "session_parts",
            sql: "(type = 'for_time') = (outcome is not null) and (type = 'for_time' or (time_cap_seconds is null and time_seconds is null and reps_at_cap is null)) and (type <> 'for_time' or ((time_cap_seconds is null or time_cap_seconds between 1 and 7200) and ((outcome = 'finished' and time_seconds between 1 and 35999 and reps_at_cap is null and (time_cap_seconds is null or time_seconds <= time_cap_seconds)) or (outcome = 'capped' and time_cap_seconds is not null and time_seconds is null and reps_at_cap >= 0))))");
    }
}
