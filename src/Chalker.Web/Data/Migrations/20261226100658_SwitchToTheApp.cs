using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261226100658_SwitchToTheApp : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "app_invited_at",
            table: "athletes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "app_later_at",
            table: "athletes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<short>(
            name: "app_later_count",
            table: "athletes",
            type: "smallint",
            nullable: false,
            defaultValue: (short)0);

        migrationBuilder.AddColumn<DateOnly>(
            name: "deletion_from",
            table: "athletes",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "read_only_from",
            table: "athletes",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "read_only_seen_on",
            table: "athletes",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "site_deleted_at",
            table: "athletes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "site_revision",
            table: "athletes",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<Guid>(
            name: "switch_backup_id",
            table: "athletes",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "switch_undone_at",
            table: "athletes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "switched_at",
            table: "athletes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "undo_seen_at",
            table: "athletes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "undone_switched_at",
            table: "athletes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_athletes_switch",
            table: "athletes",
            sql: "switched_at is not null or (switch_backup_id is null and deletion_from is null and site_deleted_at is null)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_athletes_switch",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "app_invited_at",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "app_later_at",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "app_later_count",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "deletion_from",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "read_only_from",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "read_only_seen_on",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "site_deleted_at",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "site_revision",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "switch_backup_id",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "switch_undone_at",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "switched_at",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "undo_seen_at",
            table: "athletes");

        migrationBuilder.DropColumn(
            name: "undone_switched_at",
            table: "athletes");
    }
}
