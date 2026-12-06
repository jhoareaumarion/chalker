using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206200416_PartTimes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "times",
            table: "session_parts",
            type: "smallint",
            nullable: false,
            defaultValue: (short)1);

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_times",
            table: "session_parts",
            sql: "times between 1 and 10 and (type <> 'free_form' or times = 1)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_times",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "times",
            table: "session_parts");
    }
}
