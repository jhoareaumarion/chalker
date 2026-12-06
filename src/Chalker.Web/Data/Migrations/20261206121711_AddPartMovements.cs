using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206121711_AddPartMovements : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "part_movements",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                part_id = table.Column<Guid>(type: "uuid", nullable: false),
                position = table.Column<short>(type: "smallint", nullable: false),
                movement_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_part_movements", x => x.id);
                table.CheckConstraint("ck_part_movements_position", "position between 0 and 14");
                table.ForeignKey(
                    name: "FK_part_movements_athletes_athlete_id",
                    column: x => x.athlete_id,
                    principalTable: "athletes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_part_movements_movements_movement_id",
                    column: x => x.movement_id,
                    principalTable: "movements",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_part_movements_session_parts_part_id",
                    column: x => x.part_id,
                    principalTable: "session_parts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_part_movements_athlete_id",
            table: "part_movements",
            column: "athlete_id");

        migrationBuilder.CreateIndex(
            name: "IX_part_movements_movement_id",
            table: "part_movements",
            column: "movement_id");

        migrationBuilder.CreateIndex(
            name: "IX_part_movements_part_id_movement_id",
            table: "part_movements",
            columns: new[] { "part_id", "movement_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_part_movements_part_id_position",
            table: "part_movements",
            columns: new[] { "part_id", "position" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "part_movements");
    }
}
