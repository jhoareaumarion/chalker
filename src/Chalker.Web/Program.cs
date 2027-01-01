using System.Globalization;
using Chalker.Domain;
using Chalker.Web;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Resources;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Console;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(o =>
{
    o.UseUtcTimestamp = true;
    o.TimestampFormat = "O";
});
// The framework's own request line holds the query, so the code of a return from a brand (ADR 0069). RequestLog writes
// ours, without it. This holds whatever Logging__LogLevel__* says, the console's own levels included.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter<ConsoleLoggerProvider>("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);

if (args is ["migrate"])
{
    using var loggerFactory = LoggerFactory.Create(l => l.AddConfiguration(builder.Configuration.GetSection("Logging")).AddJsonConsole());
    var logger = loggerFactory.CreateLogger("Chalker.Migrate");
    return await MigrateCommand.Run(builder.Configuration, logger);
}

if (args is ["switch", .. var switchArgs])
{
    // The operator's, in the pod (#1139): it reads the database alone, but for a deletion (#1141).
    using var loggerFactory = LoggerFactory.Create(l => l.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace).SetMinimumLevel(LogLevel.Warning));
    return await SwitchCommand.Run(switchArgs, builder.Configuration, TimeProvider.System, Console.Out, Console.Error, loggerFactory);
}

if (args is ["read-photo", .. var photoArgs])
{
    // A workstation command (#492): the keys come from the environment or user secrets, nothing else is needed.
    builder.Configuration.AddUserSecrets<Program>(optional: true);
    using var loggerFactory = LoggerFactory.Create(l => l.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace));
    return await ReadPhotoCommand.Run(photoArgs, builder.Configuration, MovementSeed.LoadCatalogue(), MovementAliases.Load(), BoardNameRules.Load(), Console.Out, Console.Error, loggerFactory.CreateLogger<PhotoReader>(), null);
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

MovementCatalogue movements;
SkillCatalogue skills;
PlaceCatalogue places;
BenchmarkCatalogue benchmarks;
try
{
    movements = MovementSeed.LoadCatalogue();
    skills = SkillSeed.LoadCatalogue();
    places = PlaceSeed.LoadCatalogue();
    benchmarks = BenchmarkSeed.LoadCatalogue(movements);
}
catch (InvalidCatalogueException e)
{
    await Console.Error.WriteLineAsync("Chalker cannot start: " + e.Message);
    return 2;
}

// French is the only culture, for text, formats and parsing (ADR 0009).
var french = CultureInfo.GetCultureInfo("fr-FR");
CultureInfo.DefaultThreadCurrentCulture = french;
CultureInfo.DefaultThreadCurrentUICulture = french;

// A session form posts a few fields per set (#138): 10 parts of 15 lines of 20 sets pass the default of 1 024 values.
builder.Services.Configure<FormOptions>(o => o.ValueCountLimit = 32 * 1024);

builder.Services.AddSingleton(Changelog.Current);
builder.Services.AddSingleton(settings);
builder.Services.AddSingleton(movements);
builder.Services.AddSingleton(MovementAliases.Load());
builder.Services.AddSingleton(BoardNameRules.Load());
builder.Services.AddSingleton(skills);
builder.Services.AddSingleton(places);
builder.Services.AddSingleton(benchmarks);
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddScoped<Clock>();
builder.Services.AddScoped<Chalker.Web.Pages.Sessions.PartText>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<CurrentAthlete>();
builder.Services.AddSingleton<SiteRules>();
builder.Services.AddScoped<SiteState>();
builder.Services.AddScoped<AndroidApp>();
builder.Services.AddDbContext<ChalkerDbContext>(o => o.UseNpgsql(settings.Database.ConnectionString));
builder.Services.AddDataProtection().SetApplicationName("Chalker").PersistKeysToDbContext<ChalkerDbContext>();

builder.Services.AddLocalization();
builder.Services.AddSingleton<ResourceManagerStringLocalizerFactory>();
builder.Services.Replace(ServiceDescriptor.Singleton<IStringLocalizerFactory, StrictStringLocalizerFactory>());

builder.Services.AddTransient<DataRequests>();
builder.Services.AddHttpClient<GitHubIssues>(c => c.Timeout = TimeSpan.FromSeconds(10));
// No redirect is followed, and no request line is logged: a device's endpoint is its secret (ADR 0027).
builder.Services.AddHttpClient<PushSender>(c => c.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })
    .RemoveAllLoggers();
builder.Services.AddHttpClient<PhotoReader>().ConfigureHttpClient(c => c.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })
    .RemoveAllLoggers();
// Open Wearables (ADR 0058): no redirect followed, since the answer to a code handed over is the redirect itself, and
// no request line logged, since that line holds the code and the state.
builder.Services.AddHttpClient<OpenWearables>().ConfigureHttpClient(c => c.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })
    .RemoveAllLoggers();
builder.Services.AddScoped<WearablesAccount>();
builder.Services.AddSingleton<PhotoReadLimit>();
builder.Services.AddSingleton<SentReports>();
builder.Services.AddSingleton<SentMovements>();
builder.Services.AddSingleton<SessionReminders>();
builder.Services.AddHostedService(services => services.GetRequiredService<SessionReminders>());
builder.Services.AddSingleton<MovementCompletionNotices>();
builder.Services.AddHostedService(services => services.GetRequiredService<MovementCompletionNotices>());
builder.Services.AddSingleton<WithingsSync>();
builder.Services.AddHostedService(services => services.GetRequiredService<WithingsSync>());
builder.Services.AddSingleton<WatchArchive>();
builder.Services.AddHostedService(services => services.GetRequiredService<WatchArchive>());
builder.Services.AddSingleton<WatchCheck>();
builder.Services.AddSingleton<BackupStore>();
builder.Services.AddSingleton<SiteCopies>();
builder.Services.AddAppRelay();
builder.Services.AddChalkerAuthentication(settings);
builder.Services.AddAppTokens(settings);
builder.Services.AddChalkerRateLimiting(settings);
builder.Services.AddAuthorization(o =>
{
    o.FallbackPolicy = Authentication.AthletePolicy;
    o.AddPolicy(Authentication.SignedInPolicy, p => p.RequireAuthenticatedUser());
});
builder.Services.AddRazorPages(o =>
{
    o.Conventions.AddPageRoute("/Skills/Tree", "skills");
    o.Conventions.AddPageRoute("/Sessions/PlanMoved", "sessions/plan/wod");
}).AddMvcOptions(o =>
{
    o.Filters.Add<AntiforgeryFailureIsForbidden>();
    o.Filters.Add<AppliedOnce>();
});
builder.Services.AddAntiforgery(o =>
{
    o.Cookie.Name = "__Host-chalker-af";
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.SameSite = SameSiteMode.Strict;
});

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

// TLS ends at the gateway: the public scheme and host come from configuration, never from request headers.
app.Use((context, next) =>
{
    context.Request.Scheme = settings.PublicUrl.Scheme;
    context.Request.Host = HostString.FromUriComponent(settings.PublicUrl.Authority);
    return next(context);
});

app.UseTrustedForwardedFor(settings);
app.UseRequestLog();
app.UseRateLimiter();
app.UseSecurityHeaders(settings);
app.UseAppApi(settings);

app.UseExceptionHandler("/error/500");
app.UseStatusCodePagesWithReExecute("/error/{0}");

// Keycloak unreachable when a sign-in starts: the French "sign-in unavailable" page, not an error.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (Exception e) when (Authentication.IsIdentityProviderUnreachable(e) && !context.Response.HasStarted)
    {
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Chalker.Auth")
            .LogWarning("Sign-in unavailable: the identity provider cannot be reached");
        context.Response.Clear();
        context.Response.Redirect(Authentication.SigninUnavailablePath);
    }
});

// Pages are never cached, so the back button after sign-out shows nothing (ADR 0004).
// Static assets set their own lifetime below.
app.Use((context, next) =>
{
    context.Response.OnStarting(() =>
    {
        if (!context.Response.Headers.ContainsKey(Microsoft.Net.Http.Headers.HeaderNames.CacheControl))
        {
            context.Response.Headers.CacheControl = "no-store";
        }

        return Task.CompletedTask;
    });
    return next(context);
});

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = c => c.Context.Response.Headers.CacheControl =
        c.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache",
});
app.UseRouting();
app.UseCrossSiteRequestRefusal();
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(french),
    SupportedCultures = [french],
    SupportedUICultures = [french],
    RequestCultureProviders = [],
});
app.UseAuthentication();
app.UseAuthorization();
app.UseReadOnlySite();
// The service worker keeps pages on the phone for one athlete only, and erases them when another one's arrives (#192).
app.Use((context, next) =>
{
    if (context.User.AthleteId() is { } athlete)
    {
        context.Response.Headers["Chalker-Athlete"] = athlete.ToString();
    }

    return next(context);
});
app.MapRazorPages();

await app.RunAsync();
return 0;

/// <summary>Entry point, visible to the integration tests.</summary>
public partial class Program;
