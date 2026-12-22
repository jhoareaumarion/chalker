using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261222063923_Nights : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "nights",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                provider = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                wake_date = table.Column<DateOnly>(type: "date", nullable: false),
                source_ids = table.Column<string[]>(type: "text[]", nullable: false),
                starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                duration_seconds = table.Column<int>(type: "integer", nullable: false),
                mean_rmssd = table.Column<double>(type: "double precision", nullable: true),
                mean_heart_rate = table.Column<double>(type: "double precision", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_nights", x => x.id);
                table.CheckConstraint("ck_nights_provider", "provider in ('polar')");
                table.CheckConstraint("ck_nights_times", "duration_seconds >= 0 and ends_at >= starts_at");
                table.ForeignKey(
                    name: "FK_nights_athletes_athlete_id",
                    column: x => x.athlete_id,
                    principalTable: "athletes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_nights_athlete_id_provider_wake_date",
            table: "nights",
            columns: new[] { "athlete_id", "provider", "wake_date" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "nights");
    }
}
