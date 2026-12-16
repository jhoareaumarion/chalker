using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261216194814_NotifyAutomaticPrs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "notified_at",
            table: "rep_max_records",
            type: "timestamp with time zone",
            nullable: true);

        // The records that exist were not celebrated and never will be: only those created from now on are.
        migrationBuilder.Sql("UPDATE rep_max_records SET notified_at = created_at");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "notified_at",
            table: "rep_max_records");
    }
}
