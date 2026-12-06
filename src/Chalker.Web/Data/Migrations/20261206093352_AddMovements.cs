using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206093352_AddMovements : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "movements",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                name_key = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                is_lift = table.Column<bool>(type: "boolean", nullable: false),
                created_by_athlete_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_movements", x => x.id);
                table.CheckConstraint("ck_movements_name_length", "char_length(btrim(name)) between 2 and 60");
                table.ForeignKey(
                    name: "FK_movements_athletes_created_by_athlete_id",
                    column: x => x.created_by_athlete_id,
                    principalTable: "athletes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_movements_created_by_athlete_id",
            table: "movements",
            column: "created_by_athlete_id");

        migrationBuilder.CreateIndex(
            name: "IX_movements_name_key",
            table: "movements",
            column: "name_key",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "movements");
    }
}
