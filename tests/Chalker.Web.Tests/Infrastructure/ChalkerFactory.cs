using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Chalker.Web.Tests.Infrastructure;

/// <summary>
/// The real application, in process, against its own migrated PostgreSQL database.
/// A request carrying the header <see cref="LocalPortHeader"/> is treated as arriving on that port.
/// </summary>
public class ChalkerFactory(PostgresServer postgres) : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string LocalPortHeader = "X-Test-Local-Port";
    public static readonly Uri PublicUrl = new("https://chalker.test");

    private string _database = "";
    private string? _connection;

    /// <summary>Settings a test class changes before the application starts.</summary>
    public Dictionary<string, string?> Settings { get; } = [];

    public bool Migrate { get; set; } = true;

    /// <summary>Stands for api.github.com (#180).</summary>
    public HttpMessageHandler? GitHub { get; set; }

    /// <summary>Replaces what the changelog page shows (ADR 0050).</summary>
    internal Operations.ChangelogView? Changelog { get; set; }

    /// <summary>Stands in for the vision service that reads the whiteboard (ADR 0041).</summary>
    public HttpMessageHandler? PhotoService { get; set; }

    /// <summary>Stands for Open Wearables (ADR 0058).</summary>
    public HttpMessageHandler? Wearables { get; set; }

    /// <summary>Stands for the token addresses of Polar and Withings (ADR 0069).</summary>
    public HttpMessageHandler? Brands { get; set; }

    /// <summary>Stands for the push services of the browsers (#216).</summary>
    public HttpMessageHandler? PushService { get; set; }

    public StubIdentityProvider Idp { get; } = new();

    public FakeTimeProvider Time { get; } = new(DateTimeOffset.UtcNow);

    public CapturedLogs Logs { get; } = new();

    public async ValueTask InitializeAsync()
    {
        // Migrated and seeded before the application starts, as the init container does in the cluster.
        _database = Migrate ? await postgres.CreateMigratedDatabase() : await postgres.CreateDatabase();
    }

    public HttpClient CreateBrowser() =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = PublicUrl, AllowAutoRedirect = false });

    public HttpClient CreateManagementClient()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(LocalPortHeader, "8081");
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        var settings = new Dictionary<string, string?>
        {
            ["Chalker:PublicUrl"] = PublicUrl.ToString(),
            ["Chalker:Auth:Authority"] = StubIdentityProvider.Issuer,
            ["Chalker:Auth:ClientId"] = "chalker",
            ["Chalker:Auth:ClientSecret"] = "client-secret",
            ["Chalker:Database:Host"] = postgres.Server.Host,
            ["Chalker:Database:Port"] = postgres.Server.Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Chalker:Database:Name"] = _database,
            ["Chalker:Database:Username"] = postgres.Server.Username,
            ["Chalker:Database:Password"] = postgres.Server.Password,
            ["Chalker:RateLimit:RequestsPerSecond"] = "100000",
            // The Polar archive's timed first pass stays out of the tests: they run a pass themselves (#965).
            ["Chalker:Wearables:FirstPassDelay"] = "1.00:00:00",
        };
        foreach (var (key, value) in Settings)
        {
            settings[key] = value;
        }

        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IStartupFilter, LocalPortStartupFilter>();
            _connection = services.Select(s => s.ImplementationInstance).OfType<Operations.ChalkerSettings>().Single().Database.ConnectionString;
            services.RemoveAll<ILoggerProvider>();
            services.AddSingleton<ILoggerProvider>(Logs);
            services.AddSingleton<TimeProvider>(Time);
            if (Changelog is { } changelog)
            {
                services.AddSingleton(changelog);
            }

            if (GitHub is { } github)
            {
                services.AddHttpClient(nameof(Operations.GitHubIssues)).ConfigurePrimaryHttpMessageHandler(() => github);
            }

            if (PhotoService is { } photo)
            {
                services.AddHttpClient(nameof(Operations.PhotoReader)).ConfigurePrimaryHttpMessageHandler(() => photo);
            }

            if (Wearables is { } wearables)
            {
                services.AddHttpClient(nameof(Operations.OpenWearables)).ConfigurePrimaryHttpMessageHandler(() => wearables);
            }

            if (Brands is { } brands)
            {
                services.AddHttpClient(nameof(Operations.RelayClient)).ConfigurePrimaryHttpMessageHandler(() => brands);
            }

            if (PushService is { } push)
            {
                services.AddHttpClient(nameof(Operations.PushSender)).ConfigurePrimaryHttpMessageHandler(() => push);
            }

            services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, o =>
            {
                o.Backchannel = new HttpClient(Idp, disposeHandler: false);
                o.TimeProvider = Time;
            });
            services.Configure<JwtBearerOptions>(Auth.AppTokens.Scheme, o => o.Backchannel = new HttpClient(Idp, disposeHandler: false));
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        // Shown with a test that fails: an answer 500 does not say why.
        foreach (var line in Logs.Lines.Where(l => l.StartsWith("Error ", StringComparison.Ordinal)))
        {
            TestContext.Current.TestOutputHelper?.WriteLine(line);
        }

        // Release this factory's idle connections, so the many test databases do not exhaust the server. Its own only: a test
        // that runs at the same time would have to open its connections again in the middle of a request.
        if (_connection is not null)
        {
            await using var own = new Npgsql.NpgsqlConnection(_connection);
            Npgsql.NpgsqlConnection.ClearPool(own);
        }

        if (_database.Length > 0)
        {
            await postgres.DropDatabase(_database);
        }

        Idp.Dispose();
        Logs.Dispose();
        GC.SuppressFinalize(this);
    }

    private sealed class LocalPortStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.LocalPort =
                    context.Request.Headers.TryGetValue(LocalPortHeader, out var port) ? int.Parse(port!, System.Globalization.CultureInfo.InvariantCulture) : 8080;
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
