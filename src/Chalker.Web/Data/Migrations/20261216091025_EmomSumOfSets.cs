using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261216091025_EmomSumOfSets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // #520: the result of a saved EMOM is the sum of its sets, #490 totals included, times the part's count; none
        // when that is 0. The rule of PartMovement.Count: a set counts its calories, metres or seconds (minutes as
        // seconds), rounded down, else its reps. Data only: intervals_completed stays for the previous release (#523).
        migrationBuilder.Sql("""
            update session_parts as p
            set total_reps = case when s.total > 0 then least(s.total, 99999) end
            from (
                select part.id, part.times * coalesce(sum(coalesce(q.counted, m.reps, 0)), 0) as total
                from session_parts as part
                left join part_movements as m on m.part_id = part.id
                left join lateral (
                    select floor(case q.unit when 'min' then q.value * 60 else q.value end)::bigint as counted
                    from part_movement_quantities as q
                    where q.line_id = m.id and q.unit in ('cal', 'm', 's', 'min') and q.value > 0
                    order by array_position(array['cal', 'm', 's', 'min'], q.unit)
                    limit 1
                ) as q on true
                where part.type = 'emom'
                group by part.id, part.times
            ) as s
            where p.id = s.id;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The totals typed before cannot be restored (daily dump, ADR 0012); the previous release reads these.
    }
}
