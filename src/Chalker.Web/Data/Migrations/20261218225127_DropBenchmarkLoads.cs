using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
/// <remarks>Contract step of #707 (#710, ADR 0003): the release before no longer selects "benchmark_loads", so it can go.</remarks>
public partial class _20261218225127_DropBenchmarkLoads : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // A choice saved by the release before #707 during its rollout; a later choice in "sex" wins.
        migrationBuilder.Sql("update athletes set sex = benchmark_loads where sex is null and benchmark_loads is not null");

        migrationBuilder.DropCheckConstraint(
            name: "ck_athletes_benchmark_loads",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "benchmark_loads",
            table: "athletes");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "benchmark_loads",
            table: "athletes",
            type: "text",
            nullable: true);

        migrationBuilder.Sql("update athletes set benchmark_loads = sex");

        migrationBuilder.AddCheckConstraint(
            name: "ck_athletes_benchmark_loads",
            table: "athletes",
            sql: "benchmark_loads in ('women', 'men')");
    }
}
