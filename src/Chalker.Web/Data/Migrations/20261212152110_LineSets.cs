using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261212152110_LineSets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_part_movements_part_id_position",
            table: "part_movements");

        migrationBuilder.DropCheckConstraint(
            name: "ck_part_movement_quantities_unit",
            table: "part_movement_quantities");

        migrationBuilder.AddColumn<short>(
            name: "set_position",
            table: "part_movements",
            type: "smallint",
            nullable: false,
            defaultValue: (short)0);

        migrationBuilder.CreateIndex(
            name: "IX_part_movements_part_id_position_set_position",
            table: "part_movements",
            columns: new[] { "part_id", "position", "set_position" },
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_part_movements_set_position",
            table: "part_movements",
            sql: "set_position between 0 and 19");

        migrationBuilder.AddCheckConstraint(
            name: "ck_part_movement_quantities_unit",
            table: "part_movement_quantities",
            sql: "unit in ('kg', 'cal', 'cal/h', 'm', 'cm', 's', 'min')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_part_movements_part_id_position_set_position",
            table: "part_movements");

        migrationBuilder.DropCheckConstraint(
            name: "ck_part_movements_set_position",
            table: "part_movements");

        migrationBuilder.DropCheckConstraint(
            name: "ck_part_movement_quantities_unit",
            table: "part_movement_quantities");

        migrationBuilder.DropColumn(
            name: "set_position",
            table: "part_movements");

        migrationBuilder.CreateIndex(
            name: "IX_part_movements_part_id_position",
            table: "part_movements",
            columns: new[] { "part_id", "position" },
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_part_movement_quantities_unit",
            table: "part_movement_quantities",
            sql: "unit in ('kg', 'cal', 'cal/h', 'm', 'cm')");
    }
}
