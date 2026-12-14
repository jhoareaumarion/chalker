using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261214125756_AddPlannedSets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "planned_sets",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                session_id = table.Column<Guid>(type: "uuid", nullable: false),
                position = table.Column<int>(type: "integer", nullable: false),
                movement_id = table.Column<Guid>(type: "uuid", nullable: false),
                reps = table.Column<short>(type: "smallint", nullable: true),
                load_kg = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                pair = table.Column<bool>(type: "boolean", nullable: false),
                seconds = table.Column<int>(type: "integer", nullable: true),
                is_warmup = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_planned_sets", x => x.id);
                table.ForeignKey(
                    name: "FK_planned_sets_athletes_athlete_id",
                    column: x => x.athlete_id,
                    principalTable: "athletes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_planned_sets_movements_movement_id",
                    column: x => x.movement_id,
                    principalTable: "movements",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_planned_sets_sessions_session_id",
                    column: x => x.session_id,
                    principalTable: "sessions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_planned_sets_athlete_id_movement_id",
            table: "planned_sets",
            columns: new[] { "athlete_id", "movement_id" });

        migrationBuilder.CreateIndex(
            name: "IX_planned_sets_movement_id",
            table: "planned_sets",
            column: "movement_id");

        migrationBuilder.CreateIndex(
            name: "IX_planned_sets_session_id_position",
            table: "planned_sets",
            columns: new[] { "session_id", "position" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "planned_sets");
    }
}
