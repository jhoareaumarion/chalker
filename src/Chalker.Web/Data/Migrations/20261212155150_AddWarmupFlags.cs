using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261212155150_AddWarmupFlags : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "is_warmup",
            table: "strength_sets",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "is_warmup",
            table: "session_parts",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "is_warmup",
            table: "part_movements",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_warmup",
            table: "session_parts",
            sql: "type <> 'free_form' or not is_warmup");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_warmup",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "is_warmup",
            table: "strength_sets");

        migrationBuilder.DropColumn(
            name: "is_warmup",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "is_warmup",
            table: "part_movements");
    }
}
