using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Chalker.Web.Tests.Infrastructure.PostgresServer))]

namespace Chalker.Web.Tests.Infrastructure;

/// <summary>
/// One PostgreSQL 18 server for the whole test run. Started with Testcontainers, unless
/// CHALKER_TEST_POSTGRES gives the connection string of a server to use instead
/// (for example "Host=localhost;Username=chalker;Password=chalker"). Each factory gets its own database,
/// copied from a template that is migrated and seeded once.
/// </summary>
public sealed class PostgresServer : IAsyncLifetime
{
    private readonly Lazy<Task<string>> _template;
    private PostgreSqlContainer? _container;

    public PostgresServer() => _template = new(CreateTemplate);

    public NpgsqlConnectionStringBuilder Server { get; private set; } = new();

    public async ValueTask InitializeAsync()
    {
        var external = Environment.GetEnvironmentVariable("CHALKER_TEST_POSTGRES");
        if (!string.IsNullOrWhiteSpace(external))
        {
            Server = new NpgsqlConnectionStringBuilder(external);
            Server.Database ??= "postgres";
            return;
        }

        // Every factory has its own database and connection pool: allow more than the default 100.
        // The data is thrown away with the container, so it lives in memory: on a busy disk, initdb alone
        // took over a minute. Testcontainers already turns fsync off.
        _container = new PostgreSqlBuilder("postgres:18")
            .WithTmpfsMount("/var/lib/postgresql")
            .WithCommand("-c", "max_connections=500")
            .Build();
        await _container.StartAsync();
        Server = new NpgsqlConnectionStringBuilder(_container.GetConnectionString());
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    /// <summary>Frees the memory, or the disk of an external server, that a finished test's database holds.</summary>
    public async Task DropDatabase(string name)
    {
        await using var connection = new NpgsqlConnection(Server.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS {name} WITH (FORCE)", connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>An empty database, without any table.</summary>
    public Task<string> CreateDatabase() => Create(template: null);

    /// <summary>A database as the init container leaves it: migrated and seeded.</summary>
    public async Task<string> CreateMigratedDatabase() => await Create(await _template.Value);

    private async Task<string> CreateTemplate()
    {
        var name = await CreateDatabase();
        // Without pooling: PostgreSQL refuses to copy a database that still has a connection.
        var connection = new NpgsqlConnectionStringBuilder(Server.ConnectionString) { Database = name, Pooling = false };
        await using var db = new ChalkerDbContext(new DbContextOptionsBuilder<ChalkerDbContext>().UseNpgsql(connection.ConnectionString).Options);
        await db.Database.MigrateAsync();
        await MovementSeed.Apply(db, MovementSeed.LoadCatalogue(), DateTimeOffset.UtcNow);
        return name;
    }

    private async Task<string> Create(string? template)
    {
        var name = "chalker_test_" + Guid.NewGuid().ToString("N")[..12];
        await using var connection = new NpgsqlConnection(Server.ConnectionString);
        await connection.OpenAsync();
        var copy = template is null ? "" : $" TEMPLATE {template}";
        await using var command = new NpgsqlCommand($"CREATE DATABASE {name}{copy}", connection);
        await command.ExecuteNonQueryAsync();
        return name;
    }
}
