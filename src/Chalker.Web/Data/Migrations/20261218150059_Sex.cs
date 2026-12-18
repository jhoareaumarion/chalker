using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261218150059_Sex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "sex",
            table: "athletes",
            type: "text",
            nullable: true);

        // Expand, then contract (ADR 0003): the choice moves to "sex" and "benchmark_loads" stays, unused, for the previous
        // release, which still reads and writes it. A choice that release saves during the rollout is not copied. #710 drops it.
        migrationBuilder.Sql("update athletes set sex = benchmark_loads");

        migrationBuilder.AddCheckConstraint(
            name: "ck_athletes_sex",
            table: "athletes",
            sql: "sex in ('women', 'men')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_athletes_sex",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "sex",
            table: "athletes");
    }
}
