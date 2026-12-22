using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #1005, ADR 0064 section 3: the four tiles of « Forme » on the home page, which replace « Régularité » and « Tendances »: the
// load of the last 7 days against the 4 blocks before and, with a watch app, the RMSSD and the sleep of the last 7 nights.
// The nights come from the stub of Open Wearables, drawn by the hourly pass.
public sealed class HomeFormeTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly StubOpenWearables _wearables = new();
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync()
    {
        _app.Settings["Chalker:Wearables:BaseUrl"] = StubOpenWearables.BaseUrl;
        _app.Settings["Chalker:Wearables:ApiKey"] = StubOpenWearables.Key;
        _app.Wearables = _wearables;
        return _app.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _wearables.Dispose();
    }

    private const string Section = "[data-home=forme]";

    private static string Kpi(IHtmlDocument page, string tile) => Said(page.QuerySelector($"{Section} [data-home=kpi-{tile}]")!);

    /// <summary>The label, the figure and the line under it of a tile, each squeezed, a space between.</summary>
    private static string Said(AngleSharp.Dom.IElement tile) => string.Join(' ', tile.QuerySelectorAll(".kpi-label, .kpi-value, .kpi-sub").Select(e => Squeezed(e.TextContent)));

    [Fact]
    public async Task The_four_tiles_tell_the_load_the_nights_and_the_sleep_and_each_links_to_its_card()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        var today = Today();
        await Saved(athlete, today, rpe: 7, minutes: 60);
        for (var week = 1; week <= 4; week++)
        {
            await Saved(athlete, today.AddDays((-7 * week) - 6), rpe: 5, minutes: 60);
        }

        await Nights(user);

        var page = await Home(browser);
        var section = page.QuerySelector(Section)!;

        Assert.Equal("Forme", section.QuerySelector("h2")?.TextContent);
        Assert.Equal("Polar", section.QuerySelector(".data-source")?.TextContent);
        Assert.Equal("/trends", section.QuerySelector(".title-actions a")?.GetAttribute("href"));
        Assert.Equal(["Séances", "Charge 7\u202fj", "VFC de nuit", "Sommeil"], section.QuerySelectorAll(".kpi-label").Select(l => l.TextContent.Trim()));
        Assert.Equal(["/profile/target", "/trends#charge", "/trends#nuits", "/trends#sommeil"], section.QuerySelectorAll(".kpi-label a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Charge 7\u202fj 420 UA +40\u202f% vs 4 sem.", Kpi(page, "load"));
        Assert.Equal("VFC de nuit \u221216\u202f% sous ta zone", Kpi(page, "rmssd"));
        Assert.Equal("Sommeil 7\u202fh\u202f30 moy. 7 nuits", Kpi(page, "sleep"));
        Assert.Equal("Charge des 7 derniers jours : 420 UA, +40\u202f% par rapport à ta moyenne sur les 4 semaines d’avant (300 UA). Voir le détail", section.QuerySelector("[data-home=kpi-load] a")!.GetAttribute("aria-label"));
        Assert.Equal("Sommeil : 7\u202fh\u202f30 en moyenne sur 7 nuits, 7\u202fh\u202f30 d’habitude. Voir le détail", section.QuerySelector("[data-home=kpi-sleep] a")!.GetAttribute("aria-label"));
        Assert.Empty(LoggedValues.Stating(_app.Logs.Lines, "420", "16"));
    }

    [Fact]
    public async Task The_charts_are_drawn_by_the_server_hidden_from_assistive_technology_and_say_nothing_by_colour_of_a_rise_or_a_fall()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        var today = Today();
        await Saved(athlete, today, rpe: 7, minutes: 60);
        for (var week = 1; week <= 4; week++)
        {
            await Saved(athlete, today.AddDays((-7 * week) - 6), rpe: 5, minutes: 60);
        }

        await Nights(user);

        var section = (await Home(browser)).QuerySelector(Section)!;

        Assert.All(section.QuerySelectorAll("svg.kpi-spark"), svg => Assert.True(svg.HasAttribute("aria-hidden")));
        var load = section.QuerySelector("[data-home=kpi-load] svg.kpi-spark")!;
        Assert.Equal(1, load.QuerySelectorAll("rect.kpi-bar-last").Length);
        Assert.Equal(4, load.QuerySelectorAll("rect.kpi-bar").Length);
        Assert.Single(load.QuerySelectorAll("path.kpi-mean"));
        var rmssd = section.QuerySelector("[data-home=kpi-rmssd] svg.kpi-spark")!;
        Assert.Single(rmssd.QuerySelectorAll("rect.kpi-band"));
        Assert.StartsWith("M2.0 ", rmssd.QuerySelector("path.kpi-line")!.GetAttribute("d"), StringComparison.Ordinal);
        var sleep = section.QuerySelector("[data-home=kpi-sleep] svg.kpi-spark")!;
        Assert.Equal(6, sleep.QuerySelectorAll("rect.kpi-sbar").Length);
        Assert.Single(sleep.QuerySelectorAll("rect.kpi-sbar-last"));
        Assert.Single(sleep.QuerySelectorAll("path.kpi-mean"));
        Assert.Empty(section.QuerySelectorAll(".delta-up, .delta-down, .tag-error, .alert"));
    }

    [Fact]
    public async Task Without_a_watch_app_it_is_the_sessions_and_the_load_only()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteId("athlete-a");
        var today = Today();
        await Saved(athlete, today, rpe: 7, minutes: 60);
        for (var week = 1; week <= 4; week++)
        {
            await Saved(athlete, today.AddDays((-7 * week) - 6), rpe: 5, minutes: 60);
        }

        var section = (await Home(browser)).QuerySelector(Section)!;

        Assert.Equal(2, section.QuerySelectorAll(".kpi").Length);
        Assert.Equal("Charge 7\u202fj 420 UA +40\u202f% vs 4 sem.", Said(section.QuerySelector("[data-home=kpi-load]")!));
        Assert.Null(section.QuerySelector(".data-source"));
    }

    [Fact]
    public async Task A_tile_without_a_value_keeps_its_place_with_a_dash_and_why()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        // A session today and nothing before: no mean to compare with, the figure stays.
        await Saved(await AthleteId("athlete-a"), Today(), rpe: 7, minutes: 60);

        var empty = await Home(browser);

        Assert.Equal(4, empty.QuerySelectorAll($"{Section} .kpi").Length);
        Assert.Equal("Charge 7\u202fj 420 UA Repère après 4 sem.", Kpi(empty, "load"));
        Assert.Equal("VFC de nuit \u2014 Pas encore de nuit", Kpi(empty, "rmssd"));
        Assert.Equal("Sommeil \u2014 Moins de 4 nuits", Kpi(empty, "sleep"));
        Assert.Empty(empty.QuerySelectorAll($"{Section} [data-home=kpi-rmssd] svg.kpi-spark, {Section} [data-home=kpi-sleep] svg.kpi-spark"));

        // Five nights: the sleep is told, the zone of the RMSSD needs 14 nights of baseline.
        for (var i = 0; i < 5; i++)
        {
            var wake = Today().AddDays(-i);
            _wearables.PolarNight(user, At(wake.AddDays(-1), 23, 0), At(wake, 6, 30), rmssd: 50);
        }

        await Pass();
        var few = await Home(browser);

        Assert.Equal("VFC de nuit \u2014 Zone dans 14 nuits", Kpi(few, "rmssd"));
        Assert.Equal("Sommeil 7\u202fh\u202f30 moy. 7 nuits", Kpi(few, "sleep"));
        Assert.Null(few.QuerySelector($"{Section} [data-home=kpi-sleep] .kpi-mean"));
    }

    [Fact]
    public async Task A_load_without_rating_or_duration_is_a_dash()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Saved(await AthleteId("athlete-a"), Today(), rpe: null, minutes: null);

        var page = await Home(browser);

        Assert.Equal("Charge 7\u202fj \u2014 Sans RPE ni durée", Kpi(page, "load"));
        Assert.Empty(page.QuerySelectorAll($"{Section} [data-home=kpi-load] svg.kpi-spark"));
    }

    [Fact]
    public async Task Without_a_done_session_the_section_is_left_out_whatever_the_watch_gave()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Nights(await Connected("athlete-a"));

        var page = await Home(browser);

        Assert.NotNull(page.QuerySelector("main h1"));
        Assert.Null(page.QuerySelector(Section));
        Assert.DoesNotContain("Forme", page.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_athlete_never_sees_another_athletes_sessions_or_nights_in_the_section()
    {
        var browserA = await _app.SignedInBrowser(StubUser.Member("isolation-athlete-a", "Athlete A"));
        var browserB = await _app.SignedInBrowser(StubUser.Member("isolation-athlete-b", "Athlete B"));
        var a = await Connected("isolation-athlete-a");
        await Connected("isolation-athlete-b");
        var athleteA = await AthleteId("isolation-athlete-a");
        var today = Today();
        await Saved(athleteA, today, rpe: 7, minutes: 60);
        for (var week = 1; week <= 4; week++)
        {
            await Saved(athleteA, today.AddDays((-7 * week) - 6), rpe: 5, minutes: 60);
        }

        await Nights(a);
        Assert.Equal(4, (await Home(browserA)).QuerySelectorAll($"{Section} .kpi").Length);

        // B has done nothing and has no night: no section at all, and so nothing of A's.
        Assert.Null((await Home(browserB)).QuerySelector(Section));
        await Saved(await AthleteId("isolation-athlete-b"), today, rpe: 3, minutes: 10);
        var b = await Home(browserB);
        Assert.Equal("Charge 7\u202fj 30 UA Repère après 4 sem.", Kpi(b, "load"));
        Assert.Equal("VFC de nuit \u2014 Pas encore de nuit", Kpi(b, "rmssd"));
        Assert.Equal("Sommeil \u2014 Moins de 4 nuits", Kpi(b, "sleep"));
    }

    private static string Squeezed(string text) => string.Join(' ', text.Split((char[])[' ', '\n', '\u00a0'], StringSplitOptions.RemoveEmptyEntries));

    private Task<IHtmlDocument> Home(HttpClient browser) => Page(browser, "/");

    /// <summary>29 nights from 23:00 to 06:30, the last 7 with an RMSSD of 50 ms, the 22 before around 60: a gap of -16 %.</summary>
    private async Task Nights(Guid user)
    {
        for (var i = 0; i < 29; i++)
        {
            var wake = Today().AddDays(-i);
            _wearables.PolarNight(user, At(wake.AddDays(-1), 23, 0), At(wake, 6, 30), rmssd: i < 7 ? 50 : i % 2 == 0 ? 55 : 65);
        }

        await Pass();
    }

    private async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.True(response.StatusCode == HttpStatusCode.OK, string.Join("\n", _app.Logs.Lines.Where(l => l.Contains("xception", StringComparison.Ordinal))));
        return await response.ReadHtml();
    }

    /// <summary>The athletes' zone, as configured for the tests.</summary>
    private TimeZoneInfo Zone => _app.Services.GetRequiredService<ChalkerSettings>().TimeZone;

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Zone).DateTime);

    /// <summary>That wall-clock time of that day in the athletes' zone.</summary>
    private DateTimeOffset At(DateOnly day, int hour, int minute)
    {
        var local = day.ToDateTime(new TimeOnly(hour, minute));
        return new(local, Zone.GetUtcOffset(local));
    }

    private async Task Pass()
    {
        _wearables.Clear();
        await _app.Services.GetRequiredService<WatchArchive>().ReadAll(TestContext.Current.CancellationToken);
    }

    /// <summary>Connects Polar as #862 does: a user in Open Wearables, and the connection Chalker remembers.</summary>
    private async Task<Guid> Connected(string subject)
    {
        var user = Guid.NewGuid();
        var now = _app.Time.GetUtcNow();
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set wearables_user_id = {user}, polar_connected_at = {now} where subject = {subject}"));
        _wearables.PolarConnections[user] = ("active", now);
        return user;
    }

    private Task<Guid> AthleteId(string subject) => Query(db => db.Athletes.Where(x => x.Subject == subject).Select(x => x.Id).SingleAsync());

    /// <summary>A done session of one Free-form part at 07:00 on <paramref name="day"/>, rated and with a typed duration when given.</summary>
    private async Task<Guid> Saved(Guid athlete, DateOnly day, int? rpe, int? minutes)
    {
        await using var db = new ChalkerDbContext(_app.Services.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
        var performed = day.ToDateTime(new TimeOnly(7, 0));
        var (input, errors) = SessionInput.Validate(performed, null, [new PartFields(PartType.FreeForm, "Hyrox sim")], performed.AddHours(2));
        Assert.Empty(errors);
        var now = _app.Time.GetUtcNow();
        var session = Session.Create(input!, now);
        session.Rate(rpe, now);
        if (minutes is { } typed)
        {
            Assert.True(session.TypeDuration(typed * 60, now));
        }

        db.Sessions.Add(session);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return session.Id;
    }

    private async Task<T> Query<T>(Func<ChalkerDbContext, Task<T>> query)
    {
        using var scope = _app.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }

    private async Task Execute(Func<ChalkerDbContext, Task<int>> command) => await Query(command);
}
