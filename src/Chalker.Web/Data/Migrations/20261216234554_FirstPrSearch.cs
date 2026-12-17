using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261216234554_FirstPrSearch : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "reps_in_reserve",
            table: "strength_sets",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "first_pr_search",
            table: "session_parts",
            type: "boolean",
            nullable: true,
            defaultValue: false);

        migrationBuilder.AddCheckConstraint(
            name: "ck_strength_sets_reps_in_reserve",
            table: "strength_sets",
            sql: "reps_in_reserve is null or reps_in_reserve between 0 and 5");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_strength_sets_reps_in_reserve",
            table: "strength_sets");

        migrationBuilder.DropColumn(
            name: "reps_in_reserve",
            table: "strength_sets");

        migrationBuilder.DropColumn(
            name: "first_pr_search",
            table: "session_parts");
    }
}
