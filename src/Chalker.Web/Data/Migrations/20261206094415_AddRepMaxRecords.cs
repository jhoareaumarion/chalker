using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206094415_AddRepMaxRecords : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "rep_max_records",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                movement_id = table.Column<Guid>(type: "uuid", nullable: false),
                reps = table.Column<short>(type: "smallint", nullable: false),
                load_kg = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                performed_on = table.Column<DateOnly>(type: "date", nullable: false),
                note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_rep_max_records", x => x.id);
                table.CheckConstraint("ck_rep_max_records_load", "load_kg > 0 and load_kg <= 500");
                table.CheckConstraint("ck_rep_max_records_reps", "reps between 1 and 20");
                table.ForeignKey(
                    name: "FK_rep_max_records_athletes_athlete_id",
                    column: x => x.athlete_id,
                    principalTable: "athletes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_rep_max_records_movements_movement_id",
                    column: x => x.movement_id,
                    principalTable: "movements",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_rep_max_records_athlete_id_movement_id_reps_performed_on_cr~",
            table: "rep_max_records",
            columns: new[] { "athlete_id", "movement_id", "reps", "performed_on", "created_at" });

        migrationBuilder.CreateIndex(
            name: "IX_rep_max_records_movement_id",
            table: "rep_max_records",
            column: "movement_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "rep_max_records");
    }
}
