using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261222123330_GarminConnection : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "garmin_connected_at",
            table: "athletes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "garmin_sensor",
            table: "athletes",
            type: "character varying(5)",
            maxLength: 5,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_athletes_garmin_sensor",
            table: "athletes",
            sql: "garmin_sensor in ('chest', 'wrist')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_athletes_garmin_sensor",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "garmin_connected_at",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "garmin_sensor",
            table: "athletes");
    }
}
