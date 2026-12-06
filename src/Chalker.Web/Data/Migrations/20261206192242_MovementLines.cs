using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206192242_MovementLines : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts");

        migrationBuilder.DropIndex(
            name: "IX_part_movements_part_id_movement_id",
            table: "part_movements");

        migrationBuilder.AddColumn<short>(
            name: "reps",
            table: "part_movements",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts",
            sql: "(type <> 'strength' or description is null) and (type <> 'free_form' or description is not null) and (description is null or char_length(description) between 1 and 2000)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_part_movements_reps",
            table: "part_movements",
            sql: "reps is null or reps between 1 and 999");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_part_movements_reps",
            table: "part_movements");

        migrationBuilder.DropColumn(
            name: "reps",
            table: "part_movements");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts",
            sql: "(type = 'strength') = (description is null) and (description is null or char_length(description) between 1 and 2000)");

        migrationBuilder.CreateIndex(
            name: "IX_part_movements_part_id_movement_id",
            table: "part_movements",
            columns: new[] { "part_id", "movement_id" },
            unique: true);
    }
}
