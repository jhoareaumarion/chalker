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

    // #707: expand step of the rename of "benchmark_loads" to "sex" (ADR 0003): existing choices are copied and the old column stays.
    [Fact]
    public async Task Existing_choices_of_loads_are_copied_to_sex_and_the_old_column_stays()
    {
        var database = await postgres.CreateDatabase();
        var connection = new NpgsqlConnectionStringBuilder(postgres.Server.ConnectionString) { Database = database }.ConnectionString;
        await using var db = new ChalkerDbContext(new DbContextOptionsBuilder<ChalkerDbContext>().UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("PlannedWodScores", TestContext.Current.CancellationToken);
        await Execute(database, """
            insert into athletes (id, issuer, subject, display_name, joined_at, last_sign_in_at, benchmark_loads)
            values ('00000000-0000-0000-0000-000000000001', 'i', 'men', 'A', now(), now(), 'men'),
                   ('00000000-0000-0000-0000-000000000002', 'i', 'women', 'B', now(), now(), 'women'),
                   ('00000000-0000-0000-0000-000000000003', 'i', 'none', 'C', now(), now(), null)
            """);

        await db.GetService<IMigrator>().MigrateAsync("Sex", TestContext.Current.CancellationToken);

        var rows = await db.Database
            .SqlQuery<string>($"select subject || '=' || coalesce(sex, 'null') || '/' || coalesce(benchmark_loads, 'null') as \"Value\" from athletes order by subject")
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["men=men/men", "none=null/null", "women=women/women"], rows);
        // The previous release keeps writing the old column: it is still accepted.
        await Execute(database, "update athletes set benchmark_loads = 'women' where subject = 'none'");
    }

    // #710: contract step of #707 (ADR 0003): a choice only in the old column is kept, then the column and its check go.
    [Fact]
    public async Task The_old_column_and_its_check_are_dropped_and_a_choice_only_there_is_copied_to_sex()
    {
        var database = await postgres.CreateDatabase();
        var connection = new NpgsqlConnectionStringBuilder(postgres.Server.ConnectionString) { Database = database }.ConnectionString;
        await using var db = new ChalkerDbContext(new DbContextOptionsBuilder<ChalkerDbContext>().UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("UnmapBenchmarkLoads", TestContext.Current.CancellationToken);
        await Execute(database, """
            insert into athletes (id, issuer, subject, display_name, joined_at, last_sign_in_at, sex, benchmark_loads)
            values ('00000000-0000-0000-0000-000000000001', 'i', 'old-only', 'A', now(), now(), null, 'men'),
                   ('00000000-0000-0000-0000-000000000002', 'i', 'both', 'B', now(), now(), 'women', 'men'),
                   ('00000000-0000-0000-0000-000000000003', 'i', 'none', 'C', now(), now(), null, null)
            """);

        await db.GetService<IMigrator>().MigrateAsync("DropBenchmarkLoads", TestContext.Current.CancellationToken);

        var rows = await db.Database
            .SqlQuery<string>($"select subject || '=' || coalesce(sex, 'null') as \"Value\" from athletes order by subject")
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["both=women", "none=null", "old-only=men"], rows);
        var left = await db.Database
            .SqlQuery<string>($"""
                select column_name as "Value" from information_schema.columns where table_name = 'athletes' and column_name = 'benchmark_loads'
                union all
                select conname as "Value" from pg_constraint where conname = 'ck_athletes_benchmark_loads'
                """)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Empty(left);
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

        await db.GetService<IMigrator>().MigrateAsync("NullPartLoads", TestContext.Current.CancellationToken);

        var loads = await db.Database
            .SqlQuery<string>($"select coalesce(load_kg::text, 'null') as \"Value\" from session_parts order by position")
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["null", "null"], loads);
    }

    // #520: a saved EMOM gets the sum of its sets as result, #490 totals included, times its count; none when it is 0.
    [Fact]
    public async Task Saved_emoms_get_the_sum_of_their_sets_as_result()
    {
        var database = await postgres.CreateDatabase();
        var connection = new NpgsqlConnectionStringBuilder(postgres.Server.ConnectionString) { Database = database }.ConnectionString;
        await using var db = new ChalkerDbContext(new DbContextOptionsBuilder<ChalkerDbContext>().UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("NullPartLoads", TestContext.Current.CancellationToken);
        const string Athlete = "'00000000-0000-0000-0000-000000000001'";
        const string Move = "'00000000-0000-0000-0000-0000000000c1'";
        static string Part(int n, string times, string? total, string completed = "10") =>
            $"insert into session_parts (id, athlete_id, session_id, position, type, description, source_kind, interval_seconds, interval_count, intervals_completed, times, total_reps) "
            + $"values ('00000000-0000-0000-0000-0000000000b{n}', {Athlete}, '00000000-0000-0000-0000-0000000000a1', {n}, 'emom', 'x', 'manual', 60, 10, {completed}, {times}, {total ?? "null"});";
        static string Set(int part, int n, int line, int set, string? reps, string? rest = null) =>
            $"insert into part_movements (id, athlete_id, part_id, position, set_position, movement_id, reps, rest_seconds) "
            + $"values ('00000000-0000-0000-0000-000000000{part}{n:D2}', {Athlete}, '00000000-0000-0000-0000-0000000000b{part}', {line}, {set}, {Move}, {reps ?? "null"}, {rest ?? "null"});";
        static string Quantity(int part, int set, string unit, string value) =>
            $"insert into part_movement_quantities (id, athlete_id, line_id, unit, value) "
            + $"values (gen_random_uuid(), {Athlete}, '00000000-0000-0000-0000-000000000{part}{set:D2}', '{unit}', {value});";
        await Execute(database, $"""
            insert into athletes (id, issuer, subject, display_name, joined_at, last_sign_in_at)
            values ({Athlete}, 'i', 's', 'A', now(), now());
            insert into movements (id, name, name_key, is_lift, created_at) values ({Move}, 'Row', 'row', false, now());
            insert into sessions (id, athlete_id, performed_on, planned_skills, created_at, updated_at)
            values ('00000000-0000-0000-0000-0000000000a1', {Athlete}, date '2026-12-01', '{"{}"}', now(), now());
            {Part(1, "1", "399", "6")}
            {Set(1, 1, 0, 0, null)} {Quantity(1, 1, "cal", "14.5")}
            {Set(1, 2, 0, 1, "9")} {Quantity(1, 2, "kg", "20")}
            {Set(1, 3, 1, 0, "3")} {Quantity(1, 3, "m", "200")}
            {Set(1, 4, 2, 0, null)} {Quantity(1, 4, "min", "1.15")}
            {Set(1, 5, 3, 0, null, "60")}
            {Part(2, "2", null)}
            {Set(2, 1, 0, 0, "10")}
            {Part(3, "1", "250")}
            {Set(3, 1, 0, 0, null)} {Quantity(3, 1, "kg", "40")}
            {Part(4, "1", null)}
            {Part(5, "1", null)}
            update session_parts set times = 10 where position = 5;
            """);
        // Past 99 999: 20 sets of 999 reps, done 10 times.
        await Execute(database, string.Concat(Enumerable.Range(0, 20).Select(s => Set(5, s + 1, 0, s, "999"))));

        await db.GetService<IMigrator>().MigrateAsync("EmomSumOfSets", TestContext.Current.CancellationToken);

        var results = await db.Database
            .SqlQuery<string>($"select coalesce(total_reps::text, 'null') || ' ' || intervals_completed as \"Value\" from session_parts order by position")
            .ToListAsync(TestContext.Current.CancellationToken);
        // 14 cal + 9 reps (kg counts nothing) + 200 m + 69 s (1,15 min) + a rest; 2 × 10; only kg; no lines; capped.
        Assert.Equal(["292 6", "20 10", "null 10", "null 10", "99999 10"], results);
    }

    // #523: contract step (ADR 0003); a load a rolled-back release wrote goes with the column, and so do the held intervals.
    [Fact]
    public async Task The_part_load_and_the_held_intervals_are_dropped_with_their_columns()
    {
        var database = await postgres.CreateDatabase();
        var connection = new NpgsqlConnectionStringBuilder(postgres.Server.ConnectionString) { Database = database }.ConnectionString;
        await using var db = new ChalkerDbContext(new DbContextOptionsBuilder<ChalkerDbContext>().UseNpgsql(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("AmrapLastRound", TestContext.Current.CancellationToken);
        await Execute(database, """
            insert into athletes (id, issuer, subject, display_name, joined_at, last_sign_in_at)
            values ('00000000-0000-0000-0000-000000000001', 'i', 's', 'A', now(), now());
            insert into sessions (id, athlete_id, performed_on, planned_skills, created_at, updated_at)
            values ('00000000-0000-0000-0000-0000000000a1', '00000000-0000-0000-0000-000000000001', date '2026-12-01', '{}', now(), now());
            insert into session_parts (id, athlete_id, session_id, position, type, description, source_kind, interval_seconds, interval_count, intervals_completed, total_reps, load_kg)
            values ('00000000-0000-0000-0000-0000000000b1', '00000000-0000-0000-0000-000000000001', '00000000-0000-0000-0000-0000000000a1', 0, 'emom', 'x', 'manual', 60, 10, 10, 120, 40);
            """);

        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);

        var columns = await db.Database
            .SqlQuery<string>($"select column_name as \"Value\" from information_schema.columns where table_name = 'session_parts' and column_name in ('load_kg', 'intervals_completed')")
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Empty(columns);
        var emom = await db.Database
            .SqlQuery<string>($"select interval_count || ' ' || total_reps as \"Value\" from session_parts")
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("10 120", emom);
        // The EMOM check still holds: an EMOM without its intervals is refused.
        await Assert.ThrowsAnyAsync<Exception>(() => Execute(database, "update session_parts set interval_count = null"));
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
