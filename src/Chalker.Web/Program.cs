using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(o =>
{
    o.UseUtcTimestamp = true;
    o.TimestampFormat = "O";
});

if (args is ["migrate"])
{
    using var loggerFactory = LoggerFactory.Create(l => l.AddConfiguration(builder.Configuration.GetSection("Logging")).AddJsonConsole());
    var logger = loggerFactory.CreateLogger("Chalker.Migrate");
    try
    {
        return await MigrateCommand.Run(builder.Configuration, logger);
    }
#pragma warning disable CA1031 // Any failure must end the init container with a non-zero code.
    catch (Exception e)
#pragma warning restore CA1031
    {
        logger.LogCritical("Migration failed: {Error}", e.Message);
        return 1;
    }
}

ChalkerSettings settings;
try
{
    settings = ChalkerSettings.Load(builder.Configuration);
}
catch (SettingsException e)
{
    await Console.Error.WriteLineAsync("Chalker cannot start, the configuration is invalid:" + Environment.NewLine + e.Message);
    return 2;
}

builder.Services.AddSingleton(settings);
builder.Services.AddDbContext<ChalkerDbContext>(o => o.UseNpgsql(settings.Database.ConnectionString));
builder.Services.AddRazorPages();

builder.WebHost.ConfigureKestrel(k =>
{
    k.ListenAnyIP(Ports.App);
    k.ListenAnyIP(Ports.Management);
});

// Below the pod's 30-second grace period: in-flight requests finish, then the process exits.
builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(25));

var app = builder.Build();

// The management port serves /healthz and /readyz and nothing else; the application port never serves them.
app.MapWhen(c => c.Connection.LocalPort == Ports.Management, m => m.Run(Health.Handle));

app.MapRazorPages();
await app.RunAsync();
return 0;

/// <summary>Entry point, visible to the integration tests.</summary>
public partial class Program;
