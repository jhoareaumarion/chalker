using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261221055011_WithingsConnection : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "wearables_user_id",
            table: "athletes",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "withings_connected_at",
            table: "athletes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_athletes_wearables_user_id",
            table: "athletes",
            column: "wearables_user_id",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_athletes_wearables_user_id",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "wearables_user_id",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "withings_connected_at",
            table: "athletes");
    }
}
