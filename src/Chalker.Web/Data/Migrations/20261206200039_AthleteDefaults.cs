using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206200039_AthleteDefaults : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "default_box_cm",
            table: "athletes",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: false,
            defaultValue: 60m);

        migrationBuilder.AddColumn<decimal>(
            name: "default_dumbbell_kg",
            table: "athletes",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: false,
            defaultValue: 12.5m);

        migrationBuilder.AddColumn<decimal>(
            name: "default_kettlebell_kg",
            table: "athletes",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: false,
            defaultValue: 12m);

        migrationBuilder.AddCheckConstraint(
            name: "ck_athletes_default_box",
            table: "athletes",
            sql: "default_box_cm in (50, 60, 75)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_athletes_default_dumbbell",
            table: "athletes",
            sql: "default_dumbbell_kg in (10, 12.5, 15, 17.5, 20, 22.5)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_athletes_default_kettlebell",
            table: "athletes",
            sql: "default_kettlebell_kg in (4, 8, 12, 16, 24, 32)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_athletes_default_box",
            table: "athletes");

        migrationBuilder.DropCheckConstraint(
            name: "ck_athletes_default_dumbbell",
            table: "athletes");

        migrationBuilder.DropCheckConstraint(
            name: "ck_athletes_default_kettlebell",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "default_box_cm",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "default_dumbbell_kg",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "default_kettlebell_kg",
            table: "athletes");
    }
}
