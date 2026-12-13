using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <summary>
/// Removes Band pull-apart, taken out of the catalogue because no movement should need a band. The <c>migrate</c> step
/// never deletes a movement, so this does. A row that a session already lists is kept: that line is the athlete's.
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
