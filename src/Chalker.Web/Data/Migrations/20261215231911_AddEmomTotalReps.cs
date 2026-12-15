using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261215231911_AddEmomTotalReps : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "total_reps",
            table: "session_parts",
            type: "integer",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_emom_total",
            table: "session_parts",
            sql: "total_reps is null or (type = 'emom' and total_reps between 1 and 99999)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_emom_total",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "total_reps",
            table: "session_parts");
    }
}
