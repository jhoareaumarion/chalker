using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261214171517_AddSessionRpe : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "rpe",
            table: "sessions",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_sessions_rpe",
            table: "sessions",
            sql: "rpe is null or (rpe between 1 and 10 and not is_planned)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_sessions_rpe",
            table: "sessions");

        migrationBuilder.DropColumn(
            name: "rpe",
            table: "sessions");
    }
}
