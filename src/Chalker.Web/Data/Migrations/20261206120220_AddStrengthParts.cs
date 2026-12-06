using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206120220_AddStrengthParts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts");

        migrationBuilder.AlterColumn<string>(
            name: "description",
            table: "session_parts",
            type: "character varying(2000)",
            maxLength: 2000,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(2000)",
            oldMaxLength: 2000);

        migrationBuilder.AddColumn<Guid>(
            name: "movement_id",
            table: "session_parts",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "note",
            table: "session_parts",
            type: "character varying(300)",
            maxLength: 300,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "strength_sets",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                part_id = table.Column<Guid>(type: "uuid", nullable: false),
                position = table.Column<short>(type: "smallint", nullable: false),
                reps = table.Column<short>(type: "smallint", nullable: false),
                load_kg = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_strength_sets", x => x.id);
                table.CheckConstraint("ck_strength_sets_load", "load_kg >= 0 and load_kg <= 500");
                table.CheckConstraint("ck_strength_sets_position", "position between 0 and 19");
                table.CheckConstraint("ck_strength_sets_reps", "reps between 1 and 100");
                table.ForeignKey(
                    name: "FK_strength_sets_athletes_athlete_id",
                    column: x => x.athlete_id,
                    principalTable: "athletes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_strength_sets_session_parts_part_id",
                    column: x => x.part_id,
                    principalTable: "session_parts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_session_parts_movement_id",
            table: "session_parts",
            column: "movement_id");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts",
            sql: "(type = 'strength') = (description is null) and (description is null or char_length(description) between 1 and 2000)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_strength",
            table: "session_parts",
            sql: "(type = 'strength') = (movement_id is not null) and (type = 'strength' or note is null) and (note is null or char_length(note) <= 300)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts",
            sql: "type in ('free_form', 'amrap', 'for_time', 'emom', 'strength')");

        migrationBuilder.CreateIndex(
            name: "IX_strength_sets_athlete_id",
            table: "strength_sets",
            column: "athlete_id");

        migrationBuilder.CreateIndex(
            name: "IX_strength_sets_part_id_position",
            table: "strength_sets",
            columns: new[] { "part_id", "position" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_session_parts_movements_movement_id",
            table: "session_parts",
            column: "movement_id",
            principalTable: "movements",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_session_parts_movements_movement_id",
            table: "session_parts");

        migrationBuilder.DropTable(
            name: "strength_sets");

        migrationBuilder.DropIndex(
            name: "IX_session_parts_movement_id",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_strength",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "movement_id",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "note",
            table: "session_parts");

        migrationBuilder.AlterColumn<string>(
            name: "description",
            table: "session_parts",
            type: "character varying(2000)",
            maxLength: 2000,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "character varying(2000)",
            oldMaxLength: 2000,
            oldNullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_description",
            table: "session_parts",
            sql: "char_length(description) between 1 and 2000");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_type",
            table: "session_parts",
            sql: "type in ('free_form', 'amrap', 'for_time', 'emom')");
    }
}
