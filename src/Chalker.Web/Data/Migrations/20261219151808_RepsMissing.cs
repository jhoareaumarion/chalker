using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261219151808_RepsMissing : Migration
{
    /// <summary>
    /// Turns a capped score from reps done into reps missing when nothing about it is in doubt (#749, ADR 0053): entered by
    /// hand, done once, every set counts its reps or whole calories and nothing else, no text that could say more (but for a
    /// benchmark, whose text is a note), and more reps in all than were done. A board read by a photo may already have said
    /// the reps missing, so its figure is left. Run again, it finds nothing more.
    /// </summary>
    internal const string Convert = """
        update session_parts as p
        set reps_missing = t.total - p.reps_at_cap, reps_at_cap = null
        from (
            select m.part_id, sum(coalesce(q.cal, m.reps))::integer as total
            from part_movements as m
            left join lateral (
                select max(value) filter (where unit = 'cal') as cal, bool_or(unit in ('m', 's', 'min')) as other
                from part_movement_quantities
                where line_id = m.id
            ) as q on true
            group by m.part_id
            having bool_and(m.rest_seconds is null and not coalesce(q.other, false) and num_nonnulls(m.reps, q.cal) = 1 and coalesce(q.cal = floor(q.cal), true))
        ) as t
        where t.part_id = p.id
            and p.type = 'for_time' and p.outcome = 'capped' and p.reps_at_cap is not null
            and p.source_kind = 'manual' and p.times = 1
            and (p.description is null or btrim(p.description) = '' or p.benchmark_key is not null)
            and t.total > p.reps_at_cap;
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_for_time",
            table: "session_parts");

        migrationBuilder.AddColumn<int>(
            name: "reps_missing",
            table: "session_parts",
            type: "integer",
            nullable: true);

        migrationBuilder.Sql(Convert);

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_for_time",
            table: "session_parts",
            sql: "(type = 'for_time' or (outcome is null and time_cap_seconds is null and time_seconds is null and reps_at_cap is null and reps_missing is null)) and (type <> 'for_time' or ((time_cap_seconds is null or time_cap_seconds between 1 and 7200) and ((outcome is null and time_seconds is null and reps_at_cap is null and reps_missing is null) or (outcome is not null and outcome = 'finished' and time_seconds is not null and time_seconds between 1 and 35999 and reps_at_cap is null and reps_missing is null and (time_cap_seconds is null or time_seconds <= time_cap_seconds)) or (outcome is not null and outcome = 'capped' and time_cap_seconds is not null and time_seconds is null and num_nonnulls(reps_missing, reps_at_cap) = 1 and (reps_missing is null or reps_missing >= 1) and (reps_at_cap is null or reps_at_cap >= 0)))))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_for_time",
            table: "session_parts");

        // The release before would read them as reps done: they lose their score instead (daily dump, ADR 0012).
        migrationBuilder.Sql("update session_parts set outcome = null where reps_missing is not null;");

        migrationBuilder.DropColumn(
            name: "reps_missing",
            table: "session_parts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_for_time",
            table: "session_parts",
            sql: "(type = 'for_time' or (outcome is null and time_cap_seconds is null and time_seconds is null and reps_at_cap is null)) and (type <> 'for_time' or ((time_cap_seconds is null or time_cap_seconds between 1 and 7200) and ((outcome is null and time_seconds is null and reps_at_cap is null) or (outcome is not null and outcome = 'finished' and time_seconds is not null and time_seconds between 1 and 35999 and reps_at_cap is null and (time_cap_seconds is null or time_seconds <= time_cap_seconds)) or (outcome is not null and outcome = 'capped' and time_cap_seconds is not null and time_seconds is null and reps_at_cap is not null and reps_at_cap >= 0))))");
    }
}
