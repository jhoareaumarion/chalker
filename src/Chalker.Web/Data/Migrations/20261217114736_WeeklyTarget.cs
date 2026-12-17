using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261217114736_WeeklyTarget : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "weekly_target",
            table: "athletes",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_athletes_weekly_target",
            table: "athletes",
            sql: "weekly_target between 1 and 7");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_athletes_weekly_target",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "weekly_target",
            table: "athletes");
    }
}
