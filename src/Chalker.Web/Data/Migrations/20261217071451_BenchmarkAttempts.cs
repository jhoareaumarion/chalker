using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261217071451_BenchmarkAttempts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_session_parts_athlete_id",
            table: "session_parts");

        migrationBuilder.AddColumn<string>(
            name: "benchmark_key",
            table: "session_parts",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "benchmark_version",
            table: "session_parts",
            type: "text",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_session_parts_athlete_id_benchmark_key",
            table: "session_parts",
            columns: new[] { "athlete_id", "benchmark_key" });

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_benchmark",
            table: "session_parts",
            sql: "(benchmark_key is null) = (benchmark_version is null) and (benchmark_key is null or (type in ('amrap', 'for_time', 'emom') and benchmark_version in ('rx', 'scaled', 'beginner')))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_session_parts_athlete_id_benchmark_key",
            table: "session_parts");

        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_benchmark",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "benchmark_key",
            table: "session_parts");

        migrationBuilder.DropColumn(
            name: "benchmark_version",
            table: "session_parts");

        migrationBuilder.CreateIndex(
            name: "IX_session_parts_athlete_id",
            table: "session_parts",
            column: "athlete_id");
    }
}
