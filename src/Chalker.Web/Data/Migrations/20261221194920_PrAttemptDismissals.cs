using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261221194920_PrAttemptDismissals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "pr_attempt_dismissals",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                movement_id = table.Column<Guid>(type: "uuid", nullable: false),
                reps = table.Column<short>(type: "smallint", nullable: false),
                estimate_kg = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_pr_attempt_dismissals", x => x.id);
                table.CheckConstraint("ck_pr_attempt_dismissals_reps", "reps in (1, 3, 5)");
                table.ForeignKey(
                    name: "FK_pr_attempt_dismissals_athletes_athlete_id",
                    column: x => x.athlete_id,
                    principalTable: "athletes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_pr_attempt_dismissals_movements_movement_id",
                    column: x => x.movement_id,
                    principalTable: "movements",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_pr_attempt_dismissals_athlete_id_movement_id_reps",
            table: "pr_attempt_dismissals",
            columns: new[] { "athlete_id", "movement_id", "reps" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_pr_attempt_dismissals_movement_id",
            table: "pr_attempt_dismissals",
            column: "movement_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "pr_attempt_dismissals");
    }
}
