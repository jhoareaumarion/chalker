using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261222082225_KettlebellTwenty : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_athletes_default_kettlebell",
            table: "athletes");

        migrationBuilder.AddCheckConstraint(
            name: "ck_athletes_default_kettlebell",
            table: "athletes",
            sql: "default_kettlebell_kg in (4, 8, 12, 16, 20, 24, 32)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_athletes_default_kettlebell",
            table: "athletes");

        migrationBuilder.AddCheckConstraint(
            name: "ck_athletes_default_kettlebell",
            table: "athletes",
            sql: "default_kettlebell_kg in (4, 8, 12, 16, 24, 32)");
    }
}
