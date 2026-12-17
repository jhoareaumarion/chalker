using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261217074521_BenchmarkLoads : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "benchmark_loads",
            table: "athletes",
            type: "text",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_athletes_benchmark_loads",
            table: "athletes",
            sql: "benchmark_loads in ('women', 'men')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_athletes_benchmark_loads",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "benchmark_loads",
            table: "athletes");
    }
}
