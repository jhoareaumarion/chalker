using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Chalker.Web.Tests.Infrastructure.PostgresServer))]

namespace Chalker.Web.Tests.Infrastructure;

/// <summary>
/// One PostgreSQL 18 server for the whole test run. Started with Testcontainers, unless
/// CHALKER_TEST_POSTGRES gives the connection string of a server to use instead
/// (for example "Host=localhost;Username=chalker;Password=chalker"). Each factory gets its own database.
/// </summary>
public sealed class PostgresServer : IAsyncLifetime
{
    private PostgreSqlContainer? _container;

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
        _container = new PostgreSqlBuilder("postgres:18").WithCommand("-c", "max_connections=500").Build();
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

    public async Task<string> CreateDatabase()
    {
        var name = "chalker_test_" + Guid.NewGuid().ToString("N")[..12];
        await using var connection = new NpgsqlConnection(Server.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
        await command.ExecuteNonQueryAsync();
        return name;
    }
}
