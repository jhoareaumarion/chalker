using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206200945_ForceLiftsAndCap : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_session_parts_movements_movement_id",
            table: "session_parts");

        migrationBuilder.DropIndex(
            name: "IX_session_parts_movement_id",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_strength",
            table: "session_parts");

        // ADR 0017: each set names its lift, copied from its part, and a Force part gets a required cap. No Force
        // part was saved before this (owner, 2026-12-06); any that was gets a cap of 60:00 so the rule holds.
        migrationBuilder.AddColumn<Guid>(
            name: "movement_id",
            table: "strength_sets",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "cap_seconds",
            table: "session_parts",
            type: "integer",
            nullable: true);

        migrationBuilder.Sql("update strength_sets s set movement_id = p.movement_id from session_parts p where p.id = s.part_id");
        migrationBuilder.Sql("update session_parts set cap_seconds = 3600 where type = 'strength'");

        migrationBuilder.AlterColumn<Guid>(
            name: "movement_id",
            table: "strength_sets",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.DropColumn(
            name: "movement_id",
            table: "session_parts");

        migrationBuilder.CreateIndex(
            name: "IX_strength_sets_movement_id",
            table: "strength_sets",
            column: "movement_id");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_strength",
            table: "session_parts",
            sql: "(type = 'strength') = (cap_seconds is not null) and (cap_seconds is null or cap_seconds between 1 and 7200) and (type = 'strength' or note is null) and (note is null or char_length(note) <= 300)");

        migrationBuilder.AddForeignKey(
            name: "FK_strength_sets_movements_movement_id",
            table: "strength_sets",
            column: "movement_id",
            principalTable: "movements",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_strength_sets_movements_movement_id",
            table: "strength_sets");

        migrationBuilder.DropIndex(
            name: "IX_strength_sets_movement_id",
            table: "strength_sets");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_strength",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "movement_id",
            table: "strength_sets");

        migrationBuilder.DropColumn(
            name: "cap_seconds",
            table: "session_parts");

        migrationBuilder.AddColumn<Guid>(
            name: "movement_id",
            table: "session_parts",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_session_parts_movement_id",
            table: "session_parts",
            column: "movement_id");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_strength",
            table: "session_parts",
            sql: "(type = 'strength') = (movement_id is not null) and (type = 'strength' or note is null) and (note is null or char_length(note) <= 300)");

        migrationBuilder.AddForeignKey(
            name: "FK_session_parts_movements_movement_id",
            table: "session_parts",
            column: "movement_id",
            principalTable: "movements",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }
}
