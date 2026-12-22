using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261222051458_PolarSensor : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "polar_sensor",
            table: "athletes",
            type: "character varying(5)",
            maxLength: 5,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_athletes_polar_sensor",
            table: "athletes",
            sql: "polar_sensor in ('chest', 'wrist')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_athletes_polar_sensor",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "polar_sensor",
            table: "athletes");
    }
}
