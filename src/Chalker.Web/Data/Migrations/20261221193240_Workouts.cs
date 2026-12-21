using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261221193240_Workouts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "workouts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                provider = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                source_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                sport = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                duration_seconds = table.Column<int>(type: "integer", nullable: false),
                average_heart_rate = table.Column<short>(type: "smallint", nullable: true),
                maximum_heart_rate = table.Column<short>(type: "smallint", nullable: true),
                distance_meters = table.Column<int>(type: "integer", nullable: true),
                zone_seconds = table.Column<int[]>(type: "integer[]", nullable: true),
                zone_lower_limits = table.Column<short[]>(type: "smallint[]", nullable: true),
                zone_upper_limits = table.Column<short[]>(type: "smallint[]", nullable: true),
                heart_rate = table.Column<short?[]>(type: "smallint[]", nullable: true),
                heart_rate_source = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                session_id = table.Column<Guid>(type: "uuid", nullable: true),
                dismissed_session_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_workouts", x => x.id);
                table.CheckConstraint("ck_workouts_heart_rate_source", "heart_rate_source in ('chest', 'wrist')");
                table.CheckConstraint("ck_workouts_provider", "provider in ('polar')");
                table.CheckConstraint("ck_workouts_times", "duration_seconds >= 0 and ends_at >= starts_at");
                table.CheckConstraint("ck_workouts_zones", "(zone_seconds is null and zone_lower_limits is null and zone_upper_limits is null) or (cardinality(zone_seconds) = 5 and cardinality(zone_lower_limits) = 5 and cardinality(zone_upper_limits) = 5)");
                table.ForeignKey(
                    name: "FK_workouts_athletes_athlete_id",
                    column: x => x.athlete_id,
                    principalTable: "athletes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_workouts_sessions_dismissed_session_id",
                    column: x => x.dismissed_session_id,
                    principalTable: "sessions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_workouts_sessions_session_id",
                    column: x => x.session_id,
                    principalTable: "sessions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "IX_workouts_athlete_id_provider_source_id",
            table: "workouts",
            columns: new[] { "athlete_id", "provider", "source_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_workouts_athlete_id_starts_at",
            table: "workouts",
            columns: new[] { "athlete_id", "starts_at" });

        migrationBuilder.CreateIndex(
            name: "IX_workouts_dismissed_session_id",
            table: "workouts",
            column: "dismissed_session_id");

        migrationBuilder.CreateIndex(
            name: "IX_workouts_session_id",
            table: "workouts",
            column: "session_id",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "workouts");
    }
}
