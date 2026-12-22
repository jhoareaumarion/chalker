using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #984, ADR 0062 section 6: one screen for every watch, which names its source from the data it shows.
public class WatchSourceTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Garmin265 = "Garmin Forerunner\u00a0265";

    private static readonly object Zones = StubOpenWearables.GarminZones((120, 95), (300, 114), (600, 133), (900, 152), (720, 171), (480, 190));

    private readonly StubOpenWearables _wearables = new();
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync()
    {
        _app.Settings["Chalker:Wearables:BaseUrl"] = StubOpenWearables.BaseUrl;
        _app.Settings["Chalker:Wearables:ApiKey"] = StubOpenWearables.Key;
        _app.Settings["Chalker:Wearables:GarminEnabled"] = "true";
        _app.Wearables = _wearables;
        return _app.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _wearables.Dispose();
    }

    [Fact]
    public async Task Every_screen_is_the_same_for_both_brands_and_names_its_own()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a", polar: false, garmin: true);
        var athlete = await AthleteId("athlete-a");
        var now = Minute(_app.Time.GetUtcNow());

        // Weeks of sessions and nights, a linked workout, one to propose, one more in the list, and a plan of today.
        for (var week = 1; week <= 5; week++)
        {
            await Saved(athlete, now.AddDays(-7 * week), rpe: 5, minutes: 60);
        }

        var linked = await Saved(athlete, now.AddHours(-26), rpe: 7);
        var proposedTo = await Saved(athlete, now.AddHours(-50), rpe: 6, minutes: 45);
        var toLink = _wearables.GarminWorkout(user, now.AddHours(-26), zones: Zones)["id"]!.ToString()!;
        _wearables.GarminWorkout(user, now.AddHours(-50), zones: Zones);
        _wearables.GarminWorkout(user, now.AddHours(-74), zones: Zones, type: "running", distance: 5800);
        for (var day = 0; day < 30; day++)
        {
            var woke = now.AddDays(-day).AddHours(-3);
            _wearables.GarminNight(user, woke.AddHours(-8), woke, rmssd: day < 7 ? 42 : 50 + (day % 3));
        }

        await Pass();
        await Link(athlete, toLink, linked);
        var (run, token) = await Plan(browser);
        string[] screens =
        [
            $"/sessions/{linked}", $"/sessions/{proposedTo}", "/sessions", "/", "/trends", $"/sessions/{linked}/rpe",
            $"/sessions/{linked}/duration", "/sessions/workouts", $"/sessions/workouts?session={proposedTo}", run,
        ];

        async Task<List<IElement>> Rendered(string app)
        {
            var pages = new List<IElement>();
            foreach (var path in screens.Append($"/profile/{app}"))
            {
                pages.Add((await Page(browser, path)).QuerySelector("main")!);
            }

            var searched = await browser.Post($"{run}?handler=Watch", token, ("startedAt", Ms(now.AddMinutes(-60))), ("endedAt", Ms(now)));
            Assert.Equal(HttpStatusCode.OK, searched.StatusCode);
            pages.Add((await searched.ReadHtml()).Body!);
            return pages;
        }

        var garmin = await Rendered("garmin");
        // The same data, as a Polar watch gives it: a Polar workout has no model.
        await Execute(db => db.Database.ExecuteSqlRawAsync(
            """
            update wearable_records set provider = 'polar';
            update workouts set provider = 'polar', device = null;
            update nights set provider = 'polar';
            update athletes set polar_connected_at = garmin_connected_at, garmin_connected_at = null where subject = 'athlete-a';
            """));
        _wearables.GarminConnections.TryRemove(user, out var connection);
        _wearables.PolarConnections[user] = connection;
        _app.Time.Advance(TimeSpan.FromSeconds(30));
        var polar = await Rendered("polar");

        for (var i = 0; i < garmin.Count; i++)
        {
            Assert.DoesNotContain("Polar", Said(garmin[i]), StringComparison.Ordinal);
            Assert.DoesNotContain("Garmin", Said(polar[i]), StringComparison.Ordinal);
            Assert.Equal(Unbranded(garmin[i]), Unbranded(polar[i]));
        }

        // Where each screen names it, in the order of the list above: a single workout with its model, the rest the brand.
        Assert.Equal([Garmin265], Sources(garmin[0]));
        Assert.Contains(Garmin265 + " · ", garmin[0].TextContent, StringComparison.Ordinal);
        Assert.StartsWith($"Séance {Garmin265} de ", garmin[1].QuerySelector("#effort .effort-watch strong")!.TextContent, StringComparison.Ordinal);
        Assert.Equal([Garmin265], Sources(garmin[2].QuerySelector($"#session-{linked} .session-head")!));
        Assert.Empty(Sources(garmin[2].QuerySelector($"#session-{proposedTo}")!));
        Assert.Contains($"Séance {Garmin265} de ", garmin[2].QuerySelector($"#session-{proposedTo} .watch-offer")!.TextContent, StringComparison.Ordinal);
        Assert.Equal(["Garmin"], Sources(garmin[3].QuerySelector("[data-home=trends] .title-row")!));
        Assert.Equal("Garmin", garmin[4].QuerySelector(".back-title .data-source")!.TextContent);
        Assert.Equal(["Garmin", "Garmin", "Garmin"], Sources(garmin[4]).Skip(1));
        Assert.Equal([Garmin265], Sources(garmin[5]));
        Assert.Equal([Garmin265], Sources(garmin[6]));
        Assert.Equal([Garmin265, Garmin265], Sources(garmin[7]));
        Assert.Equal([Garmin265, Garmin265], Sources(garmin[8]));
        Assert.Equal(["Garmin"], Sources(garmin[9].QuerySelector("[data-prep]")!.ParentElement!));
        Assert.Equal(["Polar"], Sources(polar[0]));
        Assert.Contains("Pas encore là. Garmin peut mettre quelques minutes à l’envoyer.", Said(garmin[^1]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task With_two_watches_a_card_names_those_its_data_comes_from()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a", polar: true, garmin: true);
        var athlete = await AthleteId("athlete-a");
        var now = Minute(_app.Time.GetUtcNow());
        var older = await Saved(athlete, now.AddDays(-8), rpe: 5);
        var last = await Saved(athlete, now.AddDays(-1), rpe: 7);
        _wearables.PolarExercise(user, "Xk3aP0", now.AddDays(-8));
        var unknown = _wearables.GarminWorkout(user, now.AddDays(-1), device: null)["id"]!.ToString()!;
        for (var day = 0; day < 30; day++)
        {
            var woke = now.AddDays(-day).AddHours(-3);
            _wearables.PolarNight(user, woke.AddHours(-8), woke, rmssd: day < 7 ? 42 : 50 + (day % 3));
        }

        await Pass();
        await Link(athlete, "Xk3aP0", older);

        // Both are connected, but only Polar gave something: it alone is named.
        var trends = await Page(browser, "/trends");
        Assert.Equal("Polar", trends.QuerySelector(".back-title .data-source")!.TextContent);
        Assert.Equal("Polar", trends.QuerySelector("#charge .data-source")!.TextContent);

        await Link(athlete, unknown, last);

        trends = await Page(browser, "/trends");
        Assert.Equal("Polar et Garmin", trends.QuerySelector(".back-title .data-source")!.TextContent);
        Assert.Equal("Polar et Garmin", trends.QuerySelector("#charge .data-source")!.TextContent);
        Assert.Equal("Polar", trends.QuerySelector("#nuits .data-source")!.TextContent);
        Assert.Equal("Polar", trends.QuerySelector("#sommeil .data-source")!.TextContent);
        // A Garmin workout whose model is unknown: the brand alone, and Polar is not said of it.
        var page = (await Page(browser, $"/sessions/{last}")).QuerySelector("main")!;
        Assert.Equal(["Garmin"], Sources(page));
        Assert.DoesNotContain("Polar", Said(page), StringComparison.Ordinal);

        // A typed duration equal to the watch's is the athlete's: no watch is named. Another one offers the watch's.
        await Execute(db => db.Database.ExecuteSqlAsync($"update sessions set duration_seconds = {52 * 60}, duration_source = 'typed' where id = {last}"));
        Assert.Empty(Sources((await Page(browser, $"/sessions/{last}/rpe")).QuerySelector("main")!));
        await Execute(db => db.Database.ExecuteSqlAsync($"update sessions set duration_seconds = {55 * 60} where id = {last}"));
        Assert.Equal(["Garmin"], Sources((await Page(browser, $"/sessions/{last}/rpe")).QuerySelector("main")!));
        Assert.Empty(Sources((await Page(browser, $"/sessions/{last}/duration")).QuerySelector("main")!));
    }

    // #1012: the load is read over blocks of 7 days ending today, whatever the weekday; the watch is named over the same days.
    [Fact]
    public async Task A_watch_is_named_over_the_days_the_load_is_read_from()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a", polar: false, garmin: true);
        var athlete = await AthleteId("athlete-a");
        var now = Minute(_app.Time.GetUtcNow());
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, _app.Services.GetRequiredService<ChalkerSettings>().TimeZone).DateTime);
        await Saved(athlete, now.AddHours(-3), rpe: 6, minutes: 45);
        await Saved(athlete, now.AddDays(-20), rpe: 5, minutes: 60);
        var session = await Saved(athlete, now.AddDays(-6), rpe: 7, minutes: 50);
        var workout = _wearables.GarminWorkout(user, now.AddDays(-6), zones: Zones)["id"]!.ToString()!;
        await Pass();
        await Link(athlete, workout, session);

        async Task<IDocument> DaysAgo(int days, string path)
        {
            var day = today.AddDays(-days);
            await Execute(db => db.Database.ExecuteSqlAsync($"update sessions set performed_on = {day} where id = {session}"));
            return await Page(browser, path);
        }

        // Its duration is typed: the watch gave the dose alone, which only the last 7 days show.
        Assert.Equal("Garmin", (await DaysAgo(6, "/trends")).QuerySelector("#charge .data-source")?.TextContent);
        Assert.Null((await DaysAgo(7, "/trends")).QuerySelector("#charge .data-source"));

        // The watch gave the duration: the home page's gap reads the 4 blocks of 7 days before too.
        await Execute(db => db.Database.ExecuteSqlAsync($"update sessions set duration_seconds = null, duration_source = null where id = {session}"));
        await Saved(athlete, now.AddDays(-40), rpe: 5, minutes: 60);
        Assert.Equal("Garmin", (await DaysAgo(34, "/")).QuerySelector("[data-home=trends] .data-source")?.TextContent);
        var home = await DaysAgo(35, "/");
        Assert.NotNull(home.QuerySelector("[data-home=trends]"));
        Assert.Null(home.QuerySelector("[data-home=trends] .data-source"));
    }

    private static string[] Sources(IElement element) => [.. element.QuerySelectorAll(".data-source").Select(e => e.TextContent)];

    /// <summary>What a screen says: its text and its accessible names.</summary>
    private static string Said(IElement element) => string.Join(" ", element.QuerySelectorAll("*").Select(e => e.GetAttribute("aria-label")).Prepend(element.TextContent));

    /// <summary>A screen's structure and words, the watch's brand, model and app left out.</summary>
    private static string Unbranded(IElement element)
    {
        var lines = element.QuerySelectorAll("*").Prepend(element).Select(e =>
            $"{e.LocalName} [{e.ClassName}] {e.GetAttribute("aria-label")}: {string.Join(" ", e.ChildNodes.OfType<IText>().Select(t => t.Data.Trim()))}");
        return new[] { Garmin265, "Garmin Connect", "Polar Flow", "Garmin", "Polar" }
            .Aggregate(string.Join("\n", lines), (all, name) => all.Replace(name, "{watch}", StringComparison.Ordinal));
    }

    private static DateTimeOffset Minute(DateTimeOffset at) => new(at.UtcTicks - (at.UtcTicks % TimeSpan.TicksPerMinute), TimeSpan.Zero);

    private static string Ms(DateTimeOffset at) => at.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);

    private Task Pass() => _app.Services.GetRequiredService<WatchArchive>().ReadAll(TestContext.Current.CancellationToken);

    private async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.True(response.StatusCode == HttpStatusCode.OK, path + "\n" + string.Join("\n", _app.Logs.Lines.Where(l => l.Contains("xception", StringComparison.Ordinal))));
        return await response.ReadHtml();
    }

    private async Task<Guid> Connected(string subject, bool polar, bool garmin)
    {
        var user = Guid.NewGuid();
        var now = _app.Time.GetUtcNow();
        DateTimeOffset? none = null;
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set wearables_user_id = {user}, polar_connected_at = {(polar ? now : none)}, garmin_connected_at = {(garmin ? now : none)} where subject = {subject}"));
        if (polar)
        {
            _wearables.PolarConnections[user] = ("active", now);
        }

        if (garmin)
        {
            _wearables.GarminConnections[user] = ("active", now);
        }

        return user;
    }

    /// <summary>A done session of one Free-form part at that instant, rated, with a typed duration when given.</summary>
    private async Task<Guid> Saved(Guid athlete, DateTimeOffset at, int rpe, int? minutes = null)
    {
        await using var db = Owned(athlete);
        var local = TimeZoneInfo.ConvertTime(at, _app.Services.GetRequiredService<ChalkerSettings>().TimeZone).DateTime;
        var (input, errors) = SessionInput.Validate(local, null, [new PartFields(PartType.FreeForm, "Hyrox sim")], local.AddHours(2));
        Assert.Empty(errors);
        var session = Session.Create(input!, _app.Time.GetUtcNow());
        db.Sessions.Add(session);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var seconds = minutes * 60;
        var source = minutes is null ? null : "typed";
        await db.Database.ExecuteSqlAsync($"update sessions set rpe = {rpe}, duration_seconds = {seconds}::int, duration_source = {source}::text where id = {session.Id}", TestContext.Current.CancellationToken);
        return session.Id;
    }

    private async Task Link(Guid athlete, string sourceId, Guid session)
    {
        await using var db = Owned(athlete);
        Assert.True((await db.Workouts.SingleAsync(w => w.SourceId == sourceId, TestContext.Current.CancellationToken)).Link(session));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A plan of today of a Renfo part, opened to run: its address and a token.</summary>
    private async Task<(string Run, string Token)> Plan(HttpClient browser)
    {
        string press;
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            press = (await db.Movements.SingleAsync(m => m.NameKey == "devil press", TestContext.Current.CancellationToken)).Id.ToString();
        }

        var local = TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), _app.Services.GetRequiredService<ChalkerSettings>().TimeZone).DateTime;
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", local.AddMinutes(1).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)),
            ("Parts[0].Type", "accessory"), ("Parts[0].Times", "1"),
            ("Parts[0].Movements[0]", press), ("Parts[0].Reps[0]", "12"), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "20"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var run = $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run";
        return (run, await browser.AntiforgeryToken(run));
    }

    private Task<Guid> AthleteId(string subject) => Query(db => db.Athletes.Where(x => x.Subject == subject).Select(x => x.Id).SingleAsync());

    private ChalkerDbContext Owned(Guid athlete) => new(_app.Services.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));

    private async Task<T> Query<T>(Func<ChalkerDbContext, Task<T>> query)
    {
        using var scope = _app.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }

    private Task<int> Execute(Func<ChalkerDbContext, Task<int>> command) => Query(command);
}
