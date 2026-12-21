using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261221070126_ReceivedWeighIns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_body_weights_athlete_id_measured_on",
            table: "body_weights");

        migrationBuilder.AlterColumn<decimal>(
            name: "weight_kg",
            table: "body_weights",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "numeric(5,2)",
            oldPrecision: 5,
            oldScale: 2);

        migrationBuilder.AddColumn<decimal>(
            name: "fat_mass_kg",
            table: "body_weights",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "muscle_mass_kg",
            table: "body_weights",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "source",
            table: "body_weights",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "source_at",
            table: "body_weights",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_body_weights_athlete_id_measured_on",
            table: "body_weights",
            columns: new[] { "athlete_id", "measured_on" },
            unique: true,
            filter: "source is null");

        migrationBuilder.CreateIndex(
            name: "IX_body_weights_athlete_id_source_source_at",
            table: "body_weights",
            columns: new[] { "athlete_id", "source", "source_at" },
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_body_weights_deleted",
            table: "body_weights",
            sql: "weight_kg is not null or (fat_mass_kg is null and muscle_mass_kg is null)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_body_weights_fat_mass",
            table: "body_weights",
            sql: "fat_mass_kg between 0 and 300");

        migrationBuilder.AddCheckConstraint(
            name: "ck_body_weights_muscle_mass",
            table: "body_weights",
            sql: "muscle_mass_kg between 0 and 300");

        migrationBuilder.AddCheckConstraint(
            name: "ck_body_weights_received",
            table: "body_weights",
            sql: "source is null or source_at is not null");

        migrationBuilder.AddCheckConstraint(
            name: "ck_body_weights_source",
            table: "body_weights",
            sql: "source in ('withings')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_body_weights_typed",
            table: "body_weights",
            sql: "source is not null or (weight_kg is not null and source_at is null and fat_mass_kg is null and muscle_mass_kg is null)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_body_weights_athlete_id_measured_on",
            table: "body_weights");

        migrationBuilder.DropIndex(
            name: "IX_body_weights_athlete_id_source_source_at",
            table: "body_weights");

        migrationBuilder.DropCheckConstraint(
            name: "ck_body_weights_deleted",
            table: "body_weights");

        migrationBuilder.DropCheckConstraint(
            name: "ck_body_weights_fat_mass",
            table: "body_weights");

        migrationBuilder.DropCheckConstraint(
            name: "ck_body_weights_muscle_mass",
            table: "body_weights");

        migrationBuilder.DropCheckConstraint(
            name: "ck_body_weights_received",
            table: "body_weights");

        migrationBuilder.DropCheckConstraint(
            name: "ck_body_weights_source",
            table: "body_weights");

        migrationBuilder.DropCheckConstraint(
            name: "ck_body_weights_typed",
            table: "body_weights");

        migrationBuilder.DropColumn(
            name: "fat_mass_kg",
            table: "body_weights");

        migrationBuilder.DropColumn(
            name: "muscle_mass_kg",
            table: "body_weights");

        migrationBuilder.DropColumn(
            name: "source",
            table: "body_weights");

        migrationBuilder.DropColumn(
            name: "source_at",
            table: "body_weights");

        migrationBuilder.AlterColumn<decimal>(
            name: "weight_kg",
            table: "body_weights",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: false,
            defaultValue: 0m,
            oldClrType: typeof(decimal),
            oldType: "numeric(5,2)",
            oldPrecision: 5,
            oldScale: 2,
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_body_weights_athlete_id_measured_on",
            table: "body_weights",
            columns: new[] { "athlete_id", "measured_on" },
            unique: true);
    }
}
