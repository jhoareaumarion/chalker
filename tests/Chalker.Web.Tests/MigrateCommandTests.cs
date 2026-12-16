using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Chalker.Web.Tests;

/// <summary>The init container's contract: exit 0 once the schema is current, exit 1 on any failure.</summary>
public class MigrateCommandTests(PostgresServer postgres)
{
    [Fact]
    public async Task Migrate_applies_every_migration_and_exits_0()
    {
        var database = await postgres.CreateDatabase();

        var code = await MigrateCommand.Run(Config(database), NullLogger.Instance);

        Assert.Equal(0, code);
        Assert.True(await AppliedMigrations(database) > 0);
    }

    [Fact]
    public async Task Migrate_logs_the_names_of_the_migrations_it_applies()
    {
        var database = await postgres.CreateDatabase();
        using var logs = new CapturedLogs();

        await MigrateCommand.Run(Config(database), logs.CreateLogger("Chalker.Migrate"));

        var line = Assert.Single(logs.Lines, l => l.Contains("pending migration", StringComparison.Ordinal));
        Assert.Contains("Migrations=20261205184557_Initial", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Migrate_exits_1_and_applies_nothing_when_a_migration_fails()
    {
        var database = await postgres.CreateDatabase();
        // The first migration creates "athletes": a table already there makes it fail.
        await Execute(database, "CREATE TABLE athletes (id int)");

        var code = await MigrateCommand.Run(Config(database), NullLogger.Instance);

        Assert.Equal(1, code);
        Assert.Equal(0, await AppliedMigrations(database));
    }

    [Fact]
    public async Task Migrate_exits_1_when_the_database_is_unreachable()
    {
        var database = await postgres.CreateDatabase();
        var config = Config(database, port: "1");

        var code = await MigrateCommand.Run(config, NullLogger.Instance);

        Assert.Equal(1, code);
    }

    // #15: an achievement saved before levels existed was a full unlock.
    [Fact]
    public async Task Existing_achievements_get_the_goal_as_their_level_and_the_previous_release_can_still_add_one()
    {
        var database = await postgres.CreateDatabase();
        var connection = new NpgsqlConnectionStringBuilder(postgres.Server.ConnectionString) { Database = database }.ConnectionString;
        await using var db = new ChalkerDbContext(new DbContextOptionsBuilder<ChalkerDbContext>().UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("AddAthleteTimeZone", TestContext.Current.CancellationToken);
        await Execute(database, """
            insert into athletes (id, issuer, subject, display_name, joined_at, last_sign_in_at)
            values ('00000000-0000-0000-0000-000000000001', 'i', 's', 'A', now(), now())
            """);
        const string Insert = """
            insert into skill_achievements (id, athlete_id, skill_key, achieved_on, created_at, updated_at)
            select gen_random_uuid(), '00000000-0000-0000-0000-000000000001', key, date '2026-06-01', now(), now()
            from unnest(array[{0}]) as key
            """;
        await Execute(database, string.Format(System.Globalization.CultureInfo.InvariantCulture, Insert, "'ring-row', 'wall-handstand-hold', 'legless-rope-climb'"));

        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);
        await Execute(database, string.Format(System.Globalization.CultureInfo.InvariantCulture, Insert, "'bar-dip'"));

        var levels = await db.Database
            .SqlQuery<string>($"select skill_key || '=' || level as \"Value\" from skill_achievements order by skill_key")
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal([$"bar-dip={int.MaxValue}", "legless-rope-climb=1", "ring-row=10", "wall-handstand-hold=30"], levels);
    }

    // #522: the load of a whole part is nulled (expand step); the column stays for the previous release.
    [Fact]
    public async Task Every_part_load_is_nulled_and_the_column_stays()
    {
        var database = await postgres.CreateDatabase();
        var connection = new NpgsqlConnectionStringBuilder(postgres.Server.ConnectionString) { Database = database }.ConnectionString;
        await using var db = new ChalkerDbContext(new DbContextOptionsBuilder<ChalkerDbContext>().UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("AddEmomTotalReps", TestContext.Current.CancellationToken);
        await Execute(database, """
            insert into athletes (id, issuer, subject, display_name, joined_at, last_sign_in_at)
            values ('00000000-0000-0000-0000-000000000001', 'i', 's', 'A', now(), now());
            insert into sessions (id, athlete_id, performed_on, planned_skills, created_at, updated_at)
            values ('00000000-0000-0000-0000-0000000000a1', '00000000-0000-0000-0000-000000000001', date '2026-12-01', '{}', now(), now());
            insert into session_parts (id, athlete_id, session_id, position, type, description, source_kind, duration_seconds, rounds, extra_reps, load_kg)
            values ('00000000-0000-0000-0000-0000000000b1', '00000000-0000-0000-0000-000000000001', '00000000-0000-0000-0000-0000000000a1', 0, 'amrap', 'x', 'manual', 720, 5, 0, 40.5);
            insert into session_parts (id, athlete_id, session_id, position, type, description, source_kind, load_kg)
            values ('00000000-0000-0000-0000-0000000000b2', '00000000-0000-0000-0000-000000000001', '00000000-0000-0000-0000-0000000000a1', 1, 'accessory', 'y', 'manual', 12);
            """);

        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);

        var loads = await db.Database
            .SqlQuery<string>($"select coalesce(load_kg::text, 'null') as \"Value\" from session_parts order by position")
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["null", "null"], loads);
    }

    private IConfiguration Config(string database, string? port = null) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Chalker:Database:Host"] = postgres.Server.Host,
            ["Chalker:Database:Port"] = port ?? postgres.Server.Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Chalker:Database:Name"] = database,
            ["Chalker:Database:Username"] = postgres.Server.Username,
            ["Chalker:Database:Password"] = postgres.Server.Password,
        })
        .Build();

    private async Task<long> AppliedMigrations(string database)
    {
        await using var connection = await Open(database);
        await using var command = new NpgsqlCommand(
            "SELECT CASE WHEN to_regclass('\"__EFMigrationsHistory\"') IS NULL THEN 0 ELSE (SELECT count(*) FROM \"__EFMigrationsHistory\") END",
            connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken), System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task Execute(string database, string sql)
    {
        await using var connection = await Open(database);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private async Task<NpgsqlConnection> Open(string database)
    {
        var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(postgres.Server.ConnectionString) { Database = database }.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        return connection;
    }
}
