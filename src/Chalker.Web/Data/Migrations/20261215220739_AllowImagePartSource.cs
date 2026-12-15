using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261215220739_AllowImagePartSource : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_source",
            table: "session_parts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_source",
            table: "session_parts",
            sql: "(source_kind = 'manual' and source_text is null) or (source_kind in ('text', 'image') and source_text is not null)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_session_parts_source",
            table: "session_parts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_session_parts_source",
            table: "session_parts",
            sql: "(source_kind = 'manual' and source_text is null) or (source_kind = 'text' and source_text is not null)");
    }
}
