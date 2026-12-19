using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261219161152_ForcePercent : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "prescribed_percent",
            table: "strength_sets",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_strength_sets_prescribed_percent",
            table: "strength_sets",
            sql: "prescribed_percent is null or prescribed_percent between 1 and 150");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_strength_sets_prescribed_percent",
            table: "strength_sets");

        migrationBuilder.DropColumn(
            name: "prescribed_percent",
            table: "strength_sets");
    }
}
