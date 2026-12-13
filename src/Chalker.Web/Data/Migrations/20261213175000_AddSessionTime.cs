using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261213175000_AddSessionTime : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_sessions_athlete_id_performed_on_created_at",
            table: "sessions");

        migrationBuilder.AddColumn<TimeOnly>(
            name: "performed_at",
            table: "sessions",
            type: "time without time zone",
            nullable: false,
            defaultValue: new TimeOnly(0, 0, 0));

        migrationBuilder.CreateIndex(
            name: "IX_sessions_athlete_id_performed_on_performed_at_created_at",
            table: "sessions",
            columns: new[] { "athlete_id", "performed_on", "performed_at", "created_at" },
            descending: new[] { false, true, true, true });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_sessions_athlete_id_performed_on_performed_at_created_at",
            table: "sessions");

        migrationBuilder.DropColumn(
            name: "performed_at",
            table: "sessions");

        migrationBuilder.CreateIndex(
            name: "IX_sessions_athlete_id_performed_on_created_at",
            table: "sessions",
            columns: new[] { "athlete_id", "performed_on", "created_at" },
            descending: new[] { false, true, true });
    }
}
