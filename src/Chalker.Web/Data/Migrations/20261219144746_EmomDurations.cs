using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261219144746_EmomDurations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "interval_seconds",
            table: "part_movements",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_part_movements_interval",
            table: "part_movements",
            sql: "interval_seconds is null or interval_seconds between 10 and 600");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_part_movements_interval",
            table: "part_movements");

        migrationBuilder.DropColumn(
            name: "interval_seconds",
            table: "part_movements");
    }
}
