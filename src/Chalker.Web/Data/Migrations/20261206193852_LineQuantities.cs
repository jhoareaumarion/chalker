using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206193852_LineQuantities : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "part_movement_quantities",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_id = table.Column<Guid>(type: "uuid", nullable: false),
                unit = table.Column<string>(type: "text", nullable: false),
                value = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_part_movement_quantities", x => x.id);
                table.CheckConstraint("ck_part_movement_quantities_unit", "unit in ('kg', 'cal', 'cal/h', 'm', 'cm')");
                table.CheckConstraint("ck_part_movement_quantities_value", "value > 0 and (unit <> 'kg' or value <= 500) and (unit <> 'cm' or value <= 200)");
                table.ForeignKey(
                    name: "FK_part_movement_quantities_athletes_athlete_id",
                    column: x => x.athlete_id,
                    principalTable: "athletes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_part_movement_quantities_part_movements_line_id",
                    column: x => x.line_id,
                    principalTable: "part_movements",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_part_movement_quantities_athlete_id",
            table: "part_movement_quantities",
            column: "athlete_id");

        migrationBuilder.CreateIndex(
            name: "IX_part_movement_quantities_line_id_unit",
            table: "part_movement_quantities",
            columns: new[] { "line_id", "unit" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "part_movement_quantities");
    }
}
