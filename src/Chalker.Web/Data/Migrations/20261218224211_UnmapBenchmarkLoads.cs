using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
/// <remarks>
/// Expand, then contract (ADR 0003): this release only stops mapping "athletes.benchmark_loads". The release before still
/// selects the column on every athlete query, so it and its check constraint stay in the database; the next release drops
/// them (#710).
/// </remarks>
public partial class _20261218224211_UnmapBenchmarkLoads : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
