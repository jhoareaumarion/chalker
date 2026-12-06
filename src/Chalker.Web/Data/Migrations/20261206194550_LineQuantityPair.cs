using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206194550_LineQuantityPair : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "pair",
            table: "part_movement_quantities",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddCheckConstraint(
            name: "ck_part_movement_quantities_pair",
            table: "part_movement_quantities",
            sql: "unit = 'kg' or not pair");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_part_movement_quantities_pair",
            table: "part_movement_quantities");

        migrationBuilder.DropColumn(
            name: "pair",
            table: "part_movement_quantities");
    }
}
