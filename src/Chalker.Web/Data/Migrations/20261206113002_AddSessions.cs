using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206113002_AddSessions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "sessions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                performed_on = table.Column<DateOnly>(type: "date", nullable: false),
                title = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_sessions", x => x.id);
                table.ForeignKey(
                    name: "FK_sessions_athletes_athlete_id",
                    column: x => x.athlete_id,
                    principalTable: "athletes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "session_parts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                session_id = table.Column<Guid>(type: "uuid", nullable: false),
                position = table.Column<short>(type: "smallint", nullable: false),
                type = table.Column<string>(type: "text", nullable: false),
                description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                source_kind = table.Column<string>(type: "text", nullable: false),
                source_text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_session_parts", x => x.id);
                table.CheckConstraint("ck_session_parts_description", "type <> 'free_form' or char_length(description) between 1 and 2000");
                table.CheckConstraint("ck_session_parts_position", "position between 0 and 9");
                table.CheckConstraint("ck_session_parts_source", "(source_kind = 'manual' and source_text is null) or (source_kind = 'text' and source_text is not null)");
                table.CheckConstraint("ck_session_parts_type", "type in ('free_form')");
                table.ForeignKey(
                    name: "FK_session_parts_athletes_athlete_id",
                    column: x => x.athlete_id,
                    principalTable: "athletes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_session_parts_sessions_session_id",
                    column: x => x.session_id,
                    principalTable: "sessions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_session_parts_athlete_id",
            table: "session_parts",
            column: "athlete_id");

        migrationBuilder.CreateIndex(
            name: "IX_session_parts_session_id_position",
            table: "session_parts",
            columns: new[] { "session_id", "position" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_sessions_athlete_id_performed_on_created_at",
            table: "sessions",
            columns: new[] { "athlete_id", "performed_on", "created_at" },
            descending: new[] { false, true, true });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "session_parts");

        migrationBuilder.DropTable(
            name: "sessions");
    }
}
