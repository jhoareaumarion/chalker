using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261219154156_ForTimeBlocks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short[]>(
            name: "block_rounds",
            table: "session_parts",
            type: "smallint[]",
            nullable: true);

        migrationBuilder.AddColumn<short>(
            name: "block",
            table: "part_movements",
            type: "smallint",
            nullable: false,
            defaultValue: (short)0);

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_block_rounds",
            table: "session_parts",
            sql: "block_rounds is null or (cardinality(block_rounds) between 1 and 15 and 1 <= all (block_rounds) and 99 >= all (block_rounds) and times = 1)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_part_movements_block",
            table: "part_movements",
            sql: "block between 0 and 14");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_block_rounds",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_part_movements_block",
            table: "part_movements");

        migrationBuilder.DropColumn(
            name: "block_rounds",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "block",
            table: "part_movements");
    }
}
