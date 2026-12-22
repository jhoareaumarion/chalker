using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261222134316_GarminArchive : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_workouts_provider",
            table: "workouts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_wearable_records_provider",
            table: "wearable_records");

        migrationBuilder.DropCheckConstraint(
            name: "ck_nights_provider",
            table: "nights");

        migrationBuilder.AddColumn<string>(
            name: "device",
            table: "workouts",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_workouts_provider",
            table: "workouts",
            sql: "provider in ('polar', 'garmin')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_wearable_records_provider",
            table: "wearable_records",
            sql: "provider in ('polar', 'garmin')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_nights_provider",
            table: "nights",
            sql: "provider in ('polar', 'garmin')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_workouts_provider",
            table: "workouts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_wearable_records_provider",
            table: "wearable_records");

        migrationBuilder.DropCheckConstraint(
            name: "ck_nights_provider",
            table: "nights");

        migrationBuilder.DropColumn(
            name: "device",
            table: "workouts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_workouts_provider",
            table: "workouts",
            sql: "provider in ('polar')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_wearable_records_provider",
            table: "wearable_records",
            sql: "provider in ('polar')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_nights_provider",
            table: "nights",
            sql: "provider in ('polar')");
    }
}
