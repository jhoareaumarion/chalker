using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #901, ADR 0061 section 3: the « Montre » block of a done session linked to a workout, and the line of its card. The
// workouts come from the stub of Open Wearables, drawn by the hourly pass: 52 minutes, mean 131 bpm, maximum 184 bpm,
// zones of 8, 10, 15, 10 min 50 s and 8 min 12 s (8, 10, 15, 11 and 8 minutes: a dose of 157), RR intervals of a strap.
public class WatchBlockTests(PostgresServer postgres) : IAsyncLifetime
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

    [Fact]
    public async Task A_linked_workout_shows_its_times_source_dose_heart_rate_and_zones_and_its_duration_counts_in_the_load()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", Ago(1, 18, 5), minutes: 52, average: 131);
        await Pass();
        var session = await Saved(athlete, 1, new TimeOnly(18, 0));
        await Rated(session, 7, 3000, "run");
        await Link("Xk3aP0", session);

        var page = await Page(browser, $"/sessions/{session}");
        // 7 × 52 min of the watch, not the 50 of the run.
        Assert.Equal("364", page.QuerySelector("#effort .watch-big")?.TextContent);
        Assert.Equal("RPE 7 × 52 min · durée d’après la montre", page.QuerySelector("#effort dd.hint")?.TextContent);
        var watch = page.QuerySelector("#effort .effort-watch")!;
        Assert.Equal("Polar · ceinture cardio · 18:05 – 18:57 · 52 min", watch.QuerySelector("p.muted")?.TextContent);
        Assert.Equal(["Dose cardio"], watch.QuerySelectorAll("dt").Select(d => d.TextContent));
        Assert.Equal("157", watch.QuerySelector(".watch-big")?.TextContent);
        Assert.Equal(["Montre", "Fréquence cardiaque", "Temps par zone"], watch.QuerySelectorAll("h3").Select(h => h.TextContent));
        Assert.Contains(watch.QuerySelectorAll("p.small"), p => p.TextContent == "Moyenne 131 bpm · max 184 bpm");
        var chart = watch.QuerySelector("svg.load-chart")!;
        Assert.Equal(5, chart.QuerySelectorAll("rect.hr-band").Length);
        Assert.Single(chart.QuerySelectorAll("polyline.lc-line"));
        Assert.StartsWith("Fréquence cardiaque de 18:05 à 18:57\u202f: moyenne 131 bpm, max 184 bpm à 18:05.", chart.GetAttribute("aria-label"), StringComparison.Ordinal);
        Assert.NotNull(chart.QuerySelector("circle.lc-pt"));
        Assert.Equal(
            ["Z5 167–185 8 min", "Z4 148–167 11 min", "Z3 130–148 15 min", "Z2 111–130 10 min", "Z1 93–111 8 min"],
            watch.QuerySelectorAll(".zone-list li").Select(li => string.Join(' ', li.QuerySelector(".zone-name")!.TextContent, li.QuerySelector(".num")!.TextContent)));
        Assert.Equal("100", watch.QuerySelector(".zone-list li:nth-child(3) rect")?.GetAttribute("width"));
        Assert.Null(watch.QuerySelector(".alert-warn"));
        Assert.Contains("Dissocier", watch.QuerySelector("button")?.TextContent, StringComparison.Ordinal);

        var card = (await Page(browser, "/sessions")).QuerySelector($"#session-{session}")!;
        Assert.Contains(card.QuerySelectorAll("p.muted"), p => p.TextContent == "Montre · 52 min · charge 364 UA · dose cardio 157");
        var stack = card.QuerySelector("svg.zone-stack")!;
        Assert.Equal("0 0 52 10", stack.GetAttribute("viewBox"));
        Assert.Equal("Temps par zone\u202f: Z1 8 min, Z2 10 min, Z3 15 min, Z4 11 min, Z5 8 min", stack.GetAttribute("aria-label"));
        Assert.Equal(["Z1\u202f8′", "Z2\u202f10′", "Z3\u202f15′", "Z4\u202f11′", "Z5\u202f8′"], card.QuerySelectorAll(".zone-legend .zone-key").Select(k => k.TextContent));
        Assert.Equal("true", card.QuerySelector(".zone-legend")?.GetAttribute("aria-hidden"));
        // No health value is logged (ADR 0057).
        Assert.Empty(LoggedValues.Stating(_app.Logs.Lines, "131", "157", "364"));
    }

    [Fact]
    public async Task A_typed_duration_still_wins_over_the_watch()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", Ago(1, 18, 5), minutes: 52);
        await Pass();
        var session = await Saved(athlete, 1, new TimeOnly(18, 0));
        await Rated(session, 7, 2700, "typed");
        await Link("Xk3aP0", session);

        var page = await Page(browser, $"/sessions/{session}");
        Assert.Equal("315", page.QuerySelector("#effort .watch-big")?.TextContent);
        Assert.Equal("RPE 7 × 45 min · durée saisie", page.QuerySelector("#effort dd.hint")?.TextContent);
        Assert.Contains((await Page(browser, "/sessions")).QuerySelectorAll($"#session-{session} p.muted"), p => p.TextContent == "Montre · 52 min · charge 315 UA · dose cardio 157");
    }

    [Fact]
    public async Task At_the_wrist_the_maximum_is_left_out_and_the_reading_is_said_unreliable()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", Ago(1, 18, 5), minutes: 52, average: 131);
        await Pass();
        var session = await Saved(athlete, 1, new TimeOnly(18, 0));
        await Link("Xk3aP0", session);
        await Execute(db => db.Database.ExecuteSqlAsync($"update workouts set heart_rate_source = 'wrist' where source_id = 'Xk3aP0'"));

        var watch = (await Page(browser, $"/sessions/{session}")).QuerySelector("#effort .effort-watch")!;
        Assert.Equal("Polar · poignet · 18:05 – 18:57 · 52 min", watch.QuerySelector("p.muted")?.TextContent);
        Assert.Contains(watch.QuerySelectorAll("p.small"), p => p.TextContent == "Moyenne 131 bpm");
        Assert.DoesNotContain("max", watch.QuerySelector("svg.load-chart")?.GetAttribute("aria-label"), StringComparison.Ordinal);
        Assert.Null(watch.QuerySelector("svg.load-chart circle"));
        Assert.Equal("Fréquence mesurée au poignet\u202f: peu fiable en force et en WOD.", watch.QuerySelector(".alert-warn")?.TextContent);
        // Without a rating: no load, and the block is the same; on the list and on the home page, where it waits for its rating.
        Assert.Contains((await Page(browser, "/sessions")).QuerySelectorAll($"#session-{session} p.muted"), p => p.TextContent == "Montre · 52 min · dose cardio 157");
        var home = (await Page(browser, "/")).QuerySelector($"#session-{session}");
        Assert.Contains(home!.QuerySelectorAll("p.muted"), p => p.TextContent == "Montre · 52 min · dose cardio 157");
        Assert.NotNull(home.QuerySelector("svg.zone-stack"));
    }

    [Fact]
    public async Task A_workout_without_the_pass_through_details_shows_no_source_dose_graph_or_zones()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        var exercise = _wearables.PolarExercise(user, "Bare", Ago(1, 18, 5), minutes: 52, average: 131);
        exercise.Remove("samples");
        exercise.Remove("heart_rate_zones");
        await Pass();
        var session = await Saved(athlete, 1, new TimeOnly(18, 0));
        await Rated(session, 7, null, null);
        await Link("Bare", session);

        var page = await Page(browser, $"/sessions/{session}");
        Assert.Equal("RPE 7 × 52 min · durée d’après la montre", page.QuerySelector("#effort dd.hint")?.TextContent);
        var watch = page.QuerySelector("#effort .effort-watch")!;
        Assert.Equal("Polar · 18:05 – 18:57 · 52 min", watch.QuerySelector("p.muted")?.TextContent);
        Assert.Null(watch.QuerySelector("dl"));
        Assert.Equal(["Montre", "Fréquence cardiaque"], watch.QuerySelectorAll("h3").Select(h => h.TextContent));
        Assert.Contains(watch.QuerySelectorAll("p.small"), p => p.TextContent == "Moyenne 131 bpm · max 184 bpm");
        Assert.Null(watch.QuerySelector("svg.load-chart"));
        Assert.Null(watch.QuerySelector(".zone-list"));

        var card = (await Page(browser, "/sessions")).QuerySelector($"#session-{session}")!;
        Assert.Contains(card.QuerySelectorAll("p.muted"), p => p.TextContent == "Montre · 52 min · charge 364 UA");
        Assert.Null(card.QuerySelector(".zone-stack"));
        Assert.Null(card.QuerySelector(".zone-legend"));
    }

    [Fact]
    public async Task A_cardio_workout_shows_its_distance_and_pace()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        _wearables.PolarExercise(user, "Run1", Ago(1, 7, 10), minutes: 28, sport: "RUNNING", distance: 5200);
        await Pass();
        var session = await Saved(athlete, 1, new TimeOnly(7, 10));
        await Link("Run1", session);

        var figures = (await Page(browser, $"/sessions/{session}")).QuerySelectorAll("#effort .effort-watch dl > div")
            .Select(d => (d.QuerySelector("dt")!.TextContent, d.QuerySelector("dd")!.TextContent)).ToList();
        Assert.Equal([("Dose cardio", "157"), ("Distance", "5,2 km"), ("Allure", "5:23 /km")], figures);
    }

    [Fact]
    public async Task Another_athletes_workout_never_shows_on_a_session()
    {
        var browserA = await _app.SignedInBrowser(StubUser.Member("isolation-athlete-a", "Athlete A"));
        await _app.SignedInBrowser(StubUser.Member("isolation-athlete-b", "Athlete B"));
        await Connected("isolation-athlete-a");
        var b = await Connected("isolation-athlete-b");
        var athleteA = await AthleteId("isolation-athlete-a");
        _wearables.PolarExercise(b, "TheirsB", Ago(1, 18, 5));
        await Pass();
        var session = await Saved(athleteA, 1, new TimeOnly(18, 0));
        await Rated(session, 7, 3000, "run");
        // A row of athlete B pointing at athlete A's session, as no page can make it.
        await Link("TheirsB", session);

        var page = await Page(browserA, $"/sessions/{session}");
        Assert.Equal("RPE 7 × 50 min · durée de la séance lancée", page.QuerySelector("#effort dd.hint")?.TextContent);
        Assert.Null(page.QuerySelector("#effort .effort-watch h3"));
        Assert.DoesNotContain((await Page(browserA, "/sessions")).QuerySelectorAll($"#session-{session} p.muted"), p => p.TextContent.StartsWith("Montre", StringComparison.Ordinal));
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

    // #906: the watch's value is offered under a typed duration that differs, never imposed, and taking it drops the typed one.
    [Fact]
    public async Task The_watch_is_offered_under_a_different_typed_duration_and_taking_it_lets_the_workout_count()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", Ago(1, 18, 5), minutes: 52, average: 131);
        await Pass();
        var session = await Saved(athlete, 1, new TimeOnly(18, 0));
        await Rated(session, 7, 55 * 60, "typed");
        await Link("Xk3aP0", session);

        var card = (await Page(browser, $"/sessions/{session}/rpe")).QuerySelector("[data-duration-card]")!;
        Assert.Equal("55", card.QuerySelector("[data-duration-minutes]")!.TextContent);
        Assert.Equal("· durée saisie", card.QuerySelector("[data-duration-source]")!.TextContent);
        Assert.Equal("La montre a mesuré 52 min.", card.QuerySelector(".effort-watch p")!.TextContent);
        Assert.Equal("Prendre 52 min", card.QuerySelector("button[name=Source]")!.TextContent.Trim());
        // Offered, not imposed: the page alone changes nothing.
        Assert.Equal("55 typed", await Duration(session));

        var token = await browser.AntiforgeryToken($"/sessions/{session}/rpe");
        var taken = await browser.Post($"/sessions/{session}/rpe", token, ("Rpe", "7"), ("Source", "watch"), ("Version", (await Page(browser, $"/sessions/{session}/rpe")).QuerySelector("input[name=Version]")!.GetAttribute("value")!));
        Assert.Equal(HttpStatusCode.Redirect, taken.StatusCode);

        Assert.Equal("none ", await Duration(session));
        var effort = (await Page(browser, $"/sessions/{session}")).QuerySelector("#effort")!;
        Assert.Equal("RPE 7 × 52 min · durée d’après la montre", effort.QuerySelector("dd.hint")!.TextContent);
        var after = (await Page(browser, $"/sessions/{session}/rpe")).QuerySelector("[data-duration-card]")!;
        Assert.Equal("· d’après la montre", after.QuerySelector("[data-duration-source]")!.TextContent);
        Assert.Null(after.QuerySelector("button[name=Source]"));
    }

    [Fact]
    public async Task The_watch_is_not_offered_when_it_measured_the_typed_duration()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", Ago(1, 18, 5), minutes: 52, average: 131);
        await Pass();
        var session = await Saved(athlete, 1, new TimeOnly(18, 0));
        await Rated(session, 7, 52 * 60, "typed");
        await Link("Xk3aP0", session);

        var card = (await Page(browser, $"/sessions/{session}/rpe")).QuerySelector("[data-duration-card]")!;

        Assert.Null(card.QuerySelector(".effort-watch"));
    }

    private Task<string> Duration(Guid session) =>
        Query(db => db.Database.SqlQuery<string>($"select concat(coalesce((duration_seconds / 60)::text, 'none'), ' ', coalesce(duration_source, '')) as \"Value\" from sessions where id = {session}").SingleAsync());

    /// <summary>The instant <paramref name="daysAgo"/> days before today, at that wall-clock time in the athletes' zone.</summary>
    private DateTimeOffset Ago(int daysAgo, int hour, int minute)
    {
        var local = Today().AddDays(-daysAgo).ToDateTime(new TimeOnly(hour, minute));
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

    /// <summary>A done session of one Free-form part <paramref name="daysAgo"/> days before today, at that wall-clock time.</summary>
    private async Task<Guid> Saved(Guid athlete, int daysAgo, TimeOnly at)
    {
        await using var db = Owned(athlete);
        var performed = Today().AddDays(-daysAgo).ToDateTime(at);
        var (input, errors) = SessionInput.Validate(performed, null, [new PartFields(PartType.FreeForm, "Hyrox sim")], performed.AddHours(2));
        Assert.Empty(errors);
        var session = Session.Create(input!, _app.Time.GetUtcNow());
        db.Sessions.Add(session);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return session.Id;
    }

    /// <summary>The session's rating and its own duration, as a run or the athlete wrote them.</summary>
    private Task Rated(Guid session, short rpe, int? seconds, string? source) =>
        Execute(db => db.Database.ExecuteSqlAsync($"update sessions set rpe = {rpe}, duration_seconds = {seconds}, duration_source = {source} where id = {session}"));

    private Task Link(string sourceId, Guid session) =>
        Execute(db => db.Database.ExecuteSqlAsync($"update workouts set session_id = {session} where source_id = {sourceId}"));

    private ChalkerDbContext Owned(Guid athlete) =>
        new(_app.Services.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));

    private async Task<T> Query<T>(Func<ChalkerDbContext, Task<T>> query)
    {
        using var scope = _app.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }

    private async Task Execute(Func<ChalkerDbContext, Task<int>> command) => await Query(command);
}
