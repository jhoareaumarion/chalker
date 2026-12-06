using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206195316_RestLines : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "rest_seconds",
            table: "part_movements",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_part_movements_rest",
            table: "part_movements",
            sql: "rest_seconds is null or (rest_seconds between 5 and 1800 and reps is null)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_part_movements_rest",
            table: "part_movements");

        migrationBuilder.DropColumn(
            name: "rest_seconds",
            table: "part_movements");
    }
}
