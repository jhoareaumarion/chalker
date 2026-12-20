using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261220152430_BodyMeasurements : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "height_cm",
            table: "athletes",
            type: "smallint",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "body_weights",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                weight_kg = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                measured_on = table.Column<DateOnly>(type: "date", nullable: false),
                measured_at = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_body_weights", x => x.id);
                table.CheckConstraint("ck_body_weights_weight", "weight_kg between 20 and 300");
                table.ForeignKey(
                    name: "FK_body_weights_athletes_athlete_id",
                    column: x => x.athlete_id,
                    principalTable: "athletes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_athletes_height",
            table: "athletes",
            sql: "height_cm between 100 and 250");

        migrationBuilder.CreateIndex(
            name: "IX_body_weights_athlete_id_measured_on",
            table: "body_weights",
            columns: new[] { "athlete_id", "measured_on" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "body_weights");

        migrationBuilder.DropCheckConstraint(
            name: "ck_athletes_height",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "height_cm",
            table: "athletes");
    }
}
