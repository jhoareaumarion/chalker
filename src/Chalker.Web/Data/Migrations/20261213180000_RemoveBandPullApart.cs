using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <summary>
/// Removed Band pull-apart while it was out of the catalogue. It is back in the seed file, so the <c>migrate</c> step
/// inserts it again after this has run. Kept because databases have already applied it.
/// No change to the model, hence no designer file.
/// </summary>
[DbContext(typeof(ChalkerDbContext))]
[Migration("20261213180000_RemoveBandPullApart")]
public partial class RemoveBandPullApart : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            delete from movements m
            where m.name_key = 'band pull-apart'
              and m.created_by_athlete_id is null
              and not exists (select 1 from part_movements l where l.movement_id = m.id)
              and not exists (select 1 from strength_sets s where s.movement_id = m.id);
            """);

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The row comes back with the seed file of the version rolled back to.
    }
}
