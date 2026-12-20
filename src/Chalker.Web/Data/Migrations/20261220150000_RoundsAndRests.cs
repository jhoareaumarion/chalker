using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <summary>
/// Older formats brought to their equivalent of today (#791, ADR 0054): a For Time done N times is one block of N rounds,
/// a rest said once in a Renfo of several sets is said after each set, a Renfo that holds only a rest is a rest between
/// two parts. What the rules do not fit is left untouched; <c>updated_at</c> too, so that a correction waiting on a phone
/// meets no conflict. The same rules apply at each save (<c>OlderFormats</c>). No change to the model, hence no designer file.
/// </summary>
[DbContext(typeof(ChalkerDbContext))]
[Migration("20261220150000_RoundsAndRests")]
public partial class RoundsAndRests : Migration
{
    /// <summary>Run twice, it changes nothing more.</summary>
    public const string Convert = """
        -- An attempt of a benchmark keeps its count, a difference from what the benchmark prescribes.
        update part_movements m set block = 0
        from session_parts p
        where p.id = m.part_id and p.type = 'for_time' and p.times > 1 and p.block_rounds is null and p.benchmark_key is null and m.block <> 0;

        update session_parts set block_rounds = array[times], times = 1
        where type = 'for_time' and times > 1 and block_rounds is null and benchmark_key is null;

        -- The rest was taken after each set: as many as the movement with the most sets.
        insert into part_movements (id, athlete_id, part_id, position, set_position, movement_id, rest_seconds, block)
        select uuidv7(), r.athlete_id, r.part_id, r.position, s.n, r.movement_id, r.rest_seconds, r.block
        from part_movements r
        join session_parts p on p.id = r.part_id and p.type = 'accessory' and p.times = 1 and p.block_rounds is null
        cross join lateral (
            select max(m.set_position) as last
            from part_movements m
            where m.part_id = r.part_id and m.rest_seconds is null and m.movement_id <> r.movement_id) sets
        cross join lateral generate_series(1, sets.last) as s (n)
        where r.rest_seconds is not null
          and not exists (select 1 from part_movements o where o.part_id = r.part_id and o.position = r.position and o.id <> r.id);

        -- Only where another part trains, and where no text would be lost.
        create temporary table only_rests on commit drop as
        select p.id, p.session_id, min(m.rest_seconds) as rest_seconds
        from session_parts p
        join part_movements m on m.part_id = p.id
        where p.type = 'accessory' and p.times = 1 and p.block_rounds is null and not p.is_warmup and p.description is null
        group by p.id, p.session_id
        having count(*) = 1 and min(m.rest_seconds) is not null;

        delete from only_rests r
        where not exists (
            select 1 from session_parts o
            where o.session_id = r.session_id and o.type <> 'rest' and o.id not in (select id from only_rests));

        delete from part_movements m using only_rests r where m.part_id = r.id;

        update session_parts p set type = 'rest', rest_seconds = r.rest_seconds
        from only_rests r where r.id = p.id;

        drop table only_rests;
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Convert);

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The rows stay: the release before reads them, and says the same thing.
    }
}
