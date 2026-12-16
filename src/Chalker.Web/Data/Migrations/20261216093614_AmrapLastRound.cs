using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261216093614_AmrapLastRound : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // #521: the last round of an AMRAP, per movement line. Expand only: extra_reps stays the score, and the previous
        // release, which never writes the column, keeps working.
        migrationBuilder.AddColumn<int[]>(
            name: "last_round_reps",
            table: "session_parts",
            type: "integer[]",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_last_round",
            table: "session_parts",
            sql: "last_round_reps is null or (type = 'amrap' and cardinality(last_round_reps) between 1 and 15 and 0 <= all(last_round_reps) and 99999 >= all(last_round_reps))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_last_round",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "last_round_reps",
            table: "session_parts");
    }
}
