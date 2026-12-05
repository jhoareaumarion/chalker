using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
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
