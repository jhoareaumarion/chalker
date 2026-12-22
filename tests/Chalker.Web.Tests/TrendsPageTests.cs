using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #911, ADR 0061 section 6: the page « Tendances », the weekly load against the 4 weeks before and, with a watch app,
// the cardio dose, the nights and the sleep. The workouts and nights come from the stub of Open Wearables, drawn by the
// hourly pass.
public sealed class TrendsPageTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Trends = "/trends";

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

    [Fact]
    public async Task Without_a_watch_the_load_of_the_week_is_compared_with_the_four_before_and_nothing_names_a_watch()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteId("athlete-a");
        var monday = Domain.Trends.MondayOf(Today());
        await Saved(athlete, monday, rpe: 7, minutes: 60);
        await Saved(athlete, monday, rpe: null, minutes: 60);
        for (var week = 1; week <= 4; week++)
        {
            await Saved(athlete, monday.AddDays(-7 * week), rpe: 5, minutes: 60);
        }

        var page = await Page(browser, Trends);

        var main = page.QuerySelector("main")!;
        Assert.Equal("Tendances", main.QuerySelector("h1")?.TextContent);
        var load = main.QuerySelector("#charge")!;
        Assert.Equal(["Charge 420 UA"], load.QuerySelectorAll(".watch-figures > div").Select(Figure));
        Assert.Equal("+40\u202f% par rapport à ta moyenne sur 4 semaines (300 UA).", load.QuerySelector("p:has(strong)")?.TextContent);
        Assert.Contains("1 séance de la semaine sans charge (sans RPE ou sans durée).", load.TextContent, StringComparison.Ordinal);
        var chart = load.QuerySelector("svg.load-chart[role=img]")!;
        Assert.Equal(8, chart.QuerySelectorAll("rect.tr-bar").Length);
        Assert.Equal("Cette semaine\u202f: 420 UA", chart.QuerySelector("rect.tr-bar-now title")?.TextContent);
        Assert.NotNull(chart.QuerySelector("line.tr-mean"));
        Assert.Null(main.QuerySelector("nav.anchor-bar"));
        Assert.Null(main.QuerySelector("#nuits"));
        Assert.Null(main.QuerySelector("#sommeil"));
        Assert.DoesNotContain("montre", main.TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Polar", main.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task With_a_watch_the_page_adds_the_cardio_dose_the_nights_over_the_load_and_the_sleep()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        var monday = Domain.Trends.MondayOf(Today());
        var session = await Saved(athlete, monday, rpe: 7, minutes: null);
        _wearables.PolarExercise(user, "Wod1", At(monday, 7, 0));
        // 29 nights from 23:00 to 06:30, the last 7 with an RMSSD of 50 ms, the 22 before around 60.
        for (var i = 0; i < 29; i++)
        {
            var wake = Today().AddDays(-i);
            _wearables.PolarNight(user, At(wake.AddDays(-1), 23, 0), At(wake, 6, 30), rmssd: i < 7 ? 50 : i % 2 == 0 ? 55 : 65);
        }

        await Pass();
        await Execute(db => db.Database.ExecuteSqlAsync($"update workouts set session_id = {session} where source_id = 'Wod1'"));

        var page = await Page(browser, Trends);

        var main = page.QuerySelector("main")!;
        Assert.Equal(["#charge", "#nuits", "#sommeil"], main.QuerySelectorAll("nav.anchor-bar a").Select(a => a.GetAttribute("href")));
        // The workout's 52 minutes count in the load; its zones give the dose: 8 × 1 + 10 × 2 + 15 × 3 + 11 × 4 + 8 × 5.
        Assert.Equal(["Charge 364 UA", "Dose cardio 157 avec la montre"], main.QuerySelectorAll("#charge .watch-figures > div").Select(Figure));
        Assert.Equal("Pas encore 4 semaines avant celle-ci pour comparer.", main.QuerySelector("#charge > p:not(.muted):not(.hint)")?.TextContent);

        var nights = main.QuerySelector("#nuits")!;
        Assert.Equal(["VFC de nuit \u221216\u202f% sur 7 nuits", "Fréquence de nuit 0\u202f% sur 7 nuits"], nights.QuerySelectorAll(".watch-figures > div").Select(Figure));
        var chart = nights.QuerySelector("svg.load-chart[role=img]")!;
        Assert.Equal(8, chart.QuerySelectorAll("rect.tr-bar-faint").Length);
        Assert.Equal(2, chart.QuerySelectorAll("polyline").Length);
        Assert.Equal("VFC de nuit\u202f: \u221216\u202f%", chart.QuerySelector("circle.lc-pt title")?.TextContent);
        Assert.DoesNotContain("ms", nights.TextContent.Split(' '), StringComparer.Ordinal);
        Assert.DoesNotContain("bpm", nights.TextContent, StringComparison.Ordinal);

        var sleep = main.QuerySelector("#sommeil")!;
        Assert.StartsWith("La semaine dernière, du ", sleep.QuerySelector("p.muted")?.TextContent, StringComparison.Ordinal);
        Assert.Equal(["Durée moyenne 7 h 30", "Coucher ± 0 min autour de 23:00"], sleep.QuerySelectorAll(".watch-figures > div").Select(Figure));
        Assert.Equal("7 h 30 · ± 0 min", sleep.QuerySelector(".tr-weeks dd")?.TextContent);

        // No health value is logged (ADR 0057): the load and the dose.
        Assert.Empty(LoggedValues.Stating(_app.Logs.Lines, "364", "157"));
    }

    [Fact]
    public async Task An_athlete_never_sees_another_athletes_sessions_workouts_or_nights()
    {
        var browserA = await _app.SignedInBrowser(StubUser.Member("isolation-athlete-a", "Athlete A"));
        var browserB = await _app.SignedInBrowser(StubUser.Member("isolation-athlete-b", "Athlete B"));
        var a = await Connected("isolation-athlete-a");
        await Connected("isolation-athlete-b");
        var athleteA = await AthleteId("isolation-athlete-a");
        var monday = Domain.Trends.MondayOf(Today());
        var session = await Saved(athleteA, monday, rpe: 7, minutes: null);
        _wearables.PolarExercise(a, "WodA", At(monday, 7, 0));
        for (var i = 0; i < 29; i++)
        {
            var wake = Today().AddDays(-i);
            _wearables.PolarNight(a, At(wake.AddDays(-1), 23, 0), At(wake, 6, 30), rmssd: i < 7 ? 50 : i % 2 == 0 ? 55 : 65);
        }

        await Pass();
        await Execute(db => db.Database.ExecuteSqlAsync($"update workouts set session_id = {session} where source_id = 'WodA'"));
        Assert.NotNull((await Page(browserA, Trends)).QuerySelector("#nuits"));

        var main = (await Page(browserB, Trends)).QuerySelector("main")!;

        Assert.Equal(["Charge 0 UA"], main.QuerySelectorAll("#charge .watch-figures > div").Select(Figure));
        Assert.Contains("Aucune séance avec une charge sur ces 8 semaines.", main.TextContent, StringComparison.Ordinal);
        Assert.Null(main.QuerySelector("#nuits"));
        Assert.Null(main.QuerySelector("#sommeil"));
        Assert.Null(main.QuerySelector("nav.anchor-bar"));
    }

    /// <summary>A figure as read: its name, then its value and its hint.</summary>
    private static string Figure(AngleSharp.Dom.IElement figure) => Squeezed(string.Join(' ', figure.Children.Select(c => c.TextContent)));

    private static string Squeezed(string text) => string.Join(' ', text.Split((char[])[' ', '\n', '\u00a0'], StringSplitOptions.RemoveEmptyEntries));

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
        await _app.Services.GetRequiredService<PolarArchive>().ReadAll(TestContext.Current.CancellationToken);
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
