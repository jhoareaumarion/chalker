using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261213124952_AddSkillAchievements : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "skill_achievements",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                skill_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                achieved_on = table.Column<DateOnly>(type: "date", nullable: false),
                note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_skill_achievements", x => x.id);
                table.ForeignKey(
                    name: "FK_skill_achievements_athletes_athlete_id",
                    column: x => x.athlete_id,
                    principalTable: "athletes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_skill_achievements_athlete_id_skill_key",
            table: "skill_achievements",
            columns: new[] { "athlete_id", "skill_key" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "skill_achievements");
    }
}
