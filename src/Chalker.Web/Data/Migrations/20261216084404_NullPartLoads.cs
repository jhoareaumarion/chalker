using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261216084404_NullPartLoads : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // #522, expand step (ADR 0003): the load of a whole part is gone. Data only: the column stays until #523.
        migrationBuilder.Sql("update session_parts set load_kg = null where load_kg is not null;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The loads cannot be restored (daily dump, ADR 0012).
    }
}
