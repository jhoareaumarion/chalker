using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261216190803_AutomaticPrs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "pr_declined",
            table: "strength_sets",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<Guid>(
            name: "session_id",
            table: "rep_max_records",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_rep_max_records_session_id",
            table: "rep_max_records",
            column: "session_id");

        migrationBuilder.AddForeignKey(
            name: "FK_rep_max_records_sessions_session_id",
            table: "rep_max_records",
            column: "session_id",
            principalTable: "sessions",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_rep_max_records_sessions_session_id",
            table: "rep_max_records");

        migrationBuilder.DropIndex(
            name: "IX_rep_max_records_session_id",
            table: "rep_max_records");

        migrationBuilder.DropColumn(
            name: "pr_declined",
            table: "strength_sets");

        migrationBuilder.DropColumn(
            name: "session_id",
            table: "rep_max_records");
    }
}
