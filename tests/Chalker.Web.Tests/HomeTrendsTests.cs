using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #912, ADR 0061 section 6: the section « Tendances » of the home page, this week's load against the 4 weeks before and,
// with a watch app, the gap of the night's RMSSD. The nights come from the stub of Open Wearables, drawn by the hourly pass.
public sealed class HomeTrendsTests(PostgresServer postgres) : IAsyncLifetime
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

    private const string Section = "[data-home=trends]";

    [Fact]
    public async Task The_home_page_tells_the_load_against_the_four_weeks_before_and_the_gap_of_the_nights_and_links_to_the_page()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        var monday = Domain.Trends.MondayOf(Today());
        await Saved(athlete, monday, rpe: 7, minutes: 60);
        for (var week = 1; week <= 4; week++)
        {
            await Saved(athlete, monday.AddDays(-7 * week), rpe: 5, minutes: 60);
        }

        await Nights(user);

        var section = (await Home(browser)).QuerySelector(Section)!;

        Assert.Equal("Tendances", section.QuerySelector("h2")?.TextContent);
        Assert.Equal("/trends", section.QuerySelector(".title-actions a")?.GetAttribute("href"));
        Assert.Equal(
            ["Charge de la semaine 420 UA, +40\u202f% par rapport à ta moyenne sur 4 semaines", "VFC de nuit \u221216\u202f% sur 7 nuits, par rapport à tes 4 semaines d’avant"],
            section.QuerySelectorAll("li").Select(l => Squeezed(l.TextContent)));
        Assert.Empty(LoggedValues.Stating(_app.Logs.Lines, "420", "16"));
    }

    [Fact]
    public async Task A_line_without_a_value_is_left_out()
    {
        var withoutMean = await _app.SignedInBrowser(StubUser.Member("home-trends-a", "Athlete A"));
        var withoutWatch = await _app.SignedInBrowser(StubUser.Member("home-trends-b", "Athlete B"));
        var a = await Connected("home-trends-a");
        var monday = Domain.Trends.MondayOf(Today());
        // A: a session this week and nothing before, so no mean to compare with; nights, so the RMSSD alone.
        await Saved(await AthleteId("home-trends-a"), monday, rpe: 7, minutes: 60);
        await Nights(a);
        // B: no watch app, the load alone.
        var b = await AthleteId("home-trends-b");
        await Saved(b, monday, rpe: 7, minutes: 60);
        for (var week = 1; week <= 4; week++)
        {
            await Saved(b, monday.AddDays(-7 * week), rpe: 5, minutes: 60);
        }

        var onlyRmssd = (await Home(withoutMean)).QuerySelectorAll($"{Section} li").Select(l => Squeezed(l.TextContent));
        var onlyLoad = (await Home(withoutWatch)).QuerySelectorAll($"{Section} li").Select(l => Squeezed(l.TextContent));

        Assert.Equal(["VFC de nuit \u221216\u202f% sur 7 nuits, par rapport à tes 4 semaines d’avant"], onlyRmssd);
        Assert.Equal(["Charge de la semaine 420 UA, +40\u202f% par rapport à ta moyenne sur 4 semaines"], onlyLoad);
    }

    [Fact]
    public async Task Without_any_value_the_section_is_left_out()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Saved(await AthleteId("athlete-a"), Domain.Trends.MondayOf(Today()), rpe: 7, minutes: 60);

        var page = await Home(browser);

        Assert.NotNull(page.QuerySelector("main h1"));
        Assert.Null(page.QuerySelector(Section));
        Assert.DoesNotContain("Tendances", page.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_athlete_never_sees_another_athletes_sessions_or_nights_in_the_section()
    {
        var browserA = await _app.SignedInBrowser(StubUser.Member("isolation-athlete-a", "Athlete A"));
        var browserB = await _app.SignedInBrowser(StubUser.Member("isolation-athlete-b", "Athlete B"));
        var a = await Connected("isolation-athlete-a");
        await Connected("isolation-athlete-b");
        var athleteA = await AthleteId("isolation-athlete-a");
        var monday = Domain.Trends.MondayOf(Today());
        await Saved(athleteA, monday, rpe: 7, minutes: 60);
        for (var week = 1; week <= 4; week++)
        {
            await Saved(athleteA, monday.AddDays(-7 * week), rpe: 5, minutes: 60);
        }

        await Nights(a);
        Assert.Equal(2, (await Home(browserA)).QuerySelectorAll($"{Section} li").Length);

        Assert.Null((await Home(browserB)).QuerySelector(Section));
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
