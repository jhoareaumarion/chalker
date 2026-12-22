using System.Diagnostics;
using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #903, ADR 0061 section 4: Polar is checked at once, for the athlete alone, when they ask at the end of a run and when a
// done session with nothing linked is shown, through the stub of Open Wearables. No hourly pass runs here.
public class WatchCheckTests(PostgresServer postgres) : IAsyncLifetime
{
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
    public async Task The_end_of_a_run_finds_the_workout_ticked_and_validating_links_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var (run, version, token) = await Plan(browser);
        var page = await Page(browser, run);
        var card = page.QuerySelector("#run-finish #run-watch");
        Assert.Equal("Montre", card?.QuerySelector("h2")?.TextContent);
        Assert.Equal("Synchronise ta montre avec Polar Flow, puis cherche ta séance.", card?.QuerySelector("p")?.TextContent);
        Assert.Equal("Chercher ma séance Polar", card?.QuerySelector("button[data-watch-search]")?.TextContent.Trim());
        Assert.Equal("Recherche auprès de Polar…", card?.QuerySelector("button[data-watch-search]")?.GetAttribute("data-searching"));
        Assert.Equal($"{run}?handler=Watch", card?.GetAttribute("data-watch"));
        // Nothing says a workout has not arrived before the athlete asks.
        Assert.DoesNotContain("Pas encore là", card?.TextContent, StringComparison.Ordinal);

        var now = _app.Time.GetUtcNow();
        var (started, ended) = (now.AddMinutes(-60), now.AddMinutes(-5));
        _wearables.PolarExercise(user, "Xk3aP0", started.AddMinutes(3), minutes: 52, average: 131);

        var found = await Search(browser, run, token, started, ended);
        var box = found.QuerySelector("input[name=workout]");
        var workout = await Workout("Xk3aP0");
        Assert.Equal((workout.Id.ToString(), true, "run-finish"), (box?.GetAttribute("value"), box?.HasAttribute("checked"), box?.GetAttribute("form")));
        Assert.Equal($"Associer la séance Polar de {Spoken(started.AddMinutes(3))}, 52 min", box?.ParentElement?.TextContent.Trim());
        Assert.Equal("Entraînement · moyenne 131 bpm", found.QuerySelector("p.hint")?.TextContent);
        Assert.Null(workout.SessionId);

        var saved = await browser.Post(run, token, ("version", version), ("startedAt", Ms(started)), ("endedAt", Ms(ended)),
            ("results[0].Step", "0"), ("results[0].Reps", "12"), ("results[0].Load", "20"), ("workout", workout.Id.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(Guid.Parse(Html.SessionId(saved.Headers.Location!.OriginalString)), (await Workout("Xk3aP0")).SessionId);
        Assert.Empty(LoggedValues.Stating(_app.Logs.Lines, "131"));
    }

    [Fact]
    public async Task Not_found_offers_a_retry_and_a_retry_within_15_seconds_shows_the_last_result()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var (run, version, token) = await Plan(browser);
        var now = _app.Time.GetUtcNow();
        var (started, ended) = (now.AddMinutes(-60), now.AddMinutes(-5));

        var none = await Search(browser, run, token, started, ended);
        Assert.Equal("Pas encore là. Polar peut mettre quelques minutes à l’envoyer. Réessaie, ou associe-la plus tard depuis la carte de la séance.", none.QuerySelector("p")?.TextContent);
        Assert.Equal("Réessayer", none.QuerySelector("button[data-watch-search]")?.TextContent.Trim());
        Assert.Single(Lists(user));

        // The watch synced meanwhile; a double tap does not read Polar again.
        _wearables.PolarExercise(user, "Xk3aP0", started.AddMinutes(3));
        _app.Time.Advance(TimeSpan.FromSeconds(10));
        Assert.Null((await Search(browser, run, token, started, ended)).QuerySelector("input[name=workout]"));
        Assert.Single(Lists(user));

        _app.Time.Advance(TimeSpan.FromSeconds(5));
        Assert.NotNull((await Search(browser, run, token, started, ended)).QuerySelector("input[name=workout]"));
        Assert.Equal(2, Lists(user).Count);

        // Left unticked, the session is saved without it.
        var saved = await browser.Post(run, token, ("version", version), ("startedAt", Ms(started)), ("endedAt", Ms(ended)),
            ("results[0].Step", "0"), ("results[0].Reps", "12"), ("results[0].Load", "20"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Null((await Workout("Xk3aP0")).SessionId);
    }

    [Theory]
    [InlineData("throw")]
    [InlineData("500")]
    public async Task A_failure_shows_only_not_yet_there(string failure)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var (run, _, token) = await Plan(browser);
        _wearables.Faults[$"/api/v1/providers/polar/users/{user}"] = failure == "throw" ? StubOpenWearables.Throw : () => new HttpResponseMessage(HttpStatusCode.InternalServerError);
        var now = _app.Time.GetUtcNow();

        var answer = await Search(browser, run, token, now.AddMinutes(-60), now);

        Assert.StartsWith("Pas encore là.", answer.QuerySelector("p")?.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains("Watch check failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Without_an_answer_within_a_few_seconds_the_page_shows_what_is_archived_and_the_check_goes_on()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var (run, _, token) = await Plan(browser);
        var now = _app.Time.GetUtcNow();
        _wearables.PolarExercise(user, "Xk3aP0", now.AddMinutes(-57));
        var slow = new TaskCompletionSource();
        _wearables.Delay = () => slow.Task;

        var watch = Stopwatch.StartNew();
        var answer = await Search(browser, run, token, now.AddMinutes(-60), now);
        watch.Stop();

        Assert.StartsWith("Pas encore là.", answer.QuerySelector("p")?.TextContent, StringComparison.Ordinal);
        Assert.InRange(watch.Elapsed, WatchCheck.Wait, WatchCheck.Wait + TimeSpan.FromSeconds(3));

        // Open Wearables answers at last: the check archives it for the next view.
        slow.SetResult();
        await Eventually(async () => (await Records()).Count == 1);
    }

    [Fact]
    public async Task Without_a_watch_app_the_summary_is_as_before_and_nothing_is_searched()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        // Withings only: a scale is not a watch.
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set wearables_user_id = {Guid.NewGuid()}, withings_connected_at = now() where subject = 'athlete-a'"));
        var (run, _, token) = await Plan(browser);

        Assert.Null((await Page(browser, run)).QuerySelector("#run-watch"));
        var now = _app.Time.GetUtcNow();
        var asked = await browser.Post($"{run}?handler=Watch", token, ("startedAt", Ms(now.AddMinutes(-60))), ("endedAt", Ms(now)));
        Assert.Equal(HttpStatusCode.NotFound, asked.StatusCode);
        Assert.Empty(_wearables.Requests);
    }

    [Fact]
    public async Task Opening_a_done_session_with_nothing_linked_checks_at_most_once_every_5_minutes()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var session = await Saved(await AthleteId("athlete-a"), _app.Time.GetUtcNow().AddMinutes(-70));
        _wearables.PolarExercise(user, "Xk3aP0", _app.Time.GetUtcNow().AddMinutes(-65));

        // The page does not wait for it: the next view proposes the workout.
        await Page(browser, $"/sessions/{session}");
        await Eventually(async () => (await Query(db => db.Workouts.IgnoreQueryFilters().CountAsync())) == 1);
        var page = await Page(browser, $"/sessions/{session}");
        Assert.NotNull(page.QuerySelector("#effort .effort-watch strong"));
        Assert.Single(Lists(user));

        // Another session, nothing proposed: the list within 5 minutes does not check again; after them it does.
        await Saved(await AthleteId("athlete-a"), _app.Time.GetUtcNow().AddMinutes(-30));
        await Page(browser, "/sessions");
        await Page(browser, "/");
        _app.Time.Advance(TimeSpan.FromMinutes(4));
        await Page(browser, "/sessions");
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Single(Lists(user));
        _app.Time.Advance(TimeSpan.FromMinutes(1));
        await Page(browser, "/sessions");
        await Eventually(() => Task.FromResult(Lists(user).Count == 2));
    }

    [Fact]
    public async Task The_pass_and_a_check_at_the_same_time_keep_one_workout()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", _app.Time.GetUtcNow().AddMinutes(-65));
        var archive = _app.Services.GetRequiredService<WatchArchive>();
        var athlete = await AthleteId("athlete-a");

        await Task.WhenAll(
            archive.ReadAll(TestContext.Current.CancellationToken),
            archive.CheckWorkouts(athlete, TestContext.Current.CancellationToken),
            archive.CheckWorkouts(athlete, TestContext.Current.CancellationToken));

        Assert.Single(await Records());
        Assert.Equal(1, await Query(db => db.Workouts.IgnoreQueryFilters().CountAsync()));
        // They took turns: Polar was read once for the workout.
        Assert.Single(_wearables.Requests, r => r.PathAndQuery.Contains("/workouts/Xk3aP0?", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_athlete_checks_only_their_own_Polar_and_cannot_link_another_athletes_workout()
    {
        await _app.SignedInBrowser(StubUser.Member("isolation-athlete-a", "Athlete A"));
        var browserB = await _app.SignedInBrowser(StubUser.Member("isolation-athlete-b", "Athlete B"));
        var (a, b) = (await Connected("isolation-athlete-a"), await Connected("isolation-athlete-b"));
        var now = _app.Time.GetUtcNow();
        _wearables.PolarExercise(a, "Aa1", now.AddMinutes(-57));
        var (runB, versionB, tokenB) = await Plan(browserB);

        // B's search reads B's Polar alone, and finds nothing of A's.
        Assert.Null((await Search(browserB, runB, tokenB, now.AddMinutes(-60), now)).QuerySelector("input[name=workout]"));
        Assert.All(_wearables.Requests, r => Assert.DoesNotContain(a.ToString(), r.PathAndQuery, StringComparison.Ordinal));
        Assert.Single(Lists(b));

        await _app.Services.GetRequiredService<WatchArchive>().CheckWorkouts(await AthleteId("isolation-athlete-a"), TestContext.Current.CancellationToken);
        var theirs = await Workout("Aa1");
        var saved = await browserB.Post(runB, tokenB, ("version", versionB), ("startedAt", Ms(now.AddMinutes(-60))), ("endedAt", Ms(now)),
            ("results[0].Step", "0"), ("results[0].Reps", "12"), ("results[0].Load", "20"), ("workout", theirs.Id.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Null((await Workout("Aa1")).SessionId);
        Assert.Equal(await AthleteId("isolation-athlete-a"), theirs.AthleteId);
    }

    // #983, ADR 0062 sections 3 and 5: the same search for Garmin, in what Open Wearables received.
    [Fact]
    public async Task With_a_Garmin_watch_the_run_finds_its_workout_and_the_sensor_chosen_for_Garmin_applies()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Watches("athlete-a", polar: false, garmin: true);
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set garmin_sensor = 'wrist', polar_sensor = 'chest'"));
        var (run, version, token) = await Plan(browser);
        var card = (await Page(browser, run)).QuerySelector("#run-watch")!;
        Assert.Equal("Synchronise ta montre avec Garmin Connect, puis cherche ta séance.", card.QuerySelector("p")!.TextContent);
        Assert.Equal("Chercher ma séance Garmin", card.QuerySelector("button[data-watch-search]")!.TextContent.Trim());
        var now = _app.Time.GetUtcNow();
        var (started, ended) = (now.AddMinutes(-60), now.AddMinutes(-5));
        var id = _wearables.GarminWorkout(user, started.AddMinutes(3))["id"]!.ToString()!;

        var found = await Search(browser, run, token, started, ended);

        Assert.StartsWith("Associer la séance Garmin", found.QuerySelector("input[name=workout]")!.ParentElement!.TextContent.Trim(), StringComparison.Ordinal);
        Assert.DoesNotContain(_wearables.Requests, r => r.PathAndQuery.Contains("polar", StringComparison.Ordinal));
        var saved = await browser.Post(run, token, ("version", version), ("startedAt", Ms(started)), ("endedAt", Ms(ended)),
            ("results[0].Step", "0"), ("results[0].Reps", "12"), ("results[0].Load", "20"), ("workout", (await Workout(id)).Id.ToString()));
        var session = Html.SessionId(saved.Headers.Location!.OriginalString);
        Assert.Equal(Guid.Parse(session), (await Workout(id)).SessionId);

        // The wrist: no maximum, no graph, and the warning.
        var effort = (await Page(browser, $"/sessions/{session}")).QuerySelector("#effort .effort-watch")!;
        Assert.Contains("poignet", effort.QuerySelector("p.muted")!.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("181", effort.TextContent, StringComparison.Ordinal);
        Assert.Null(effort.QuerySelector("svg.hr-chart"));
        Assert.DoesNotContain("Polar", effort.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task With_two_watches_both_are_searched_one_is_proposed_and_the_other_stays_in_the_list()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Watches("athlete-a", polar: true, garmin: true);
        var (run, _, _) = await Plan(browser);
        var card = (await Page(browser, run)).QuerySelector("#run-watch")!;
        Assert.Equal("Synchronise ta montre avec Polar Flow ou Garmin Connect, puis cherche ta séance.", card.QuerySelector("p")!.TextContent);
        Assert.Equal("Chercher ma séance", card.QuerySelector("button[data-watch-search]")!.TextContent.Trim());
        Assert.Equal("Recherche auprès de Polar et Garmin…", card.QuerySelector("button[data-watch-search]")!.GetAttribute("data-searching"));

        var start = new DateTimeOffset(_app.Time.GetUtcNow().AddMinutes(-70).UtcDateTime.AddTicks(-(_app.Time.GetUtcNow().AddMinutes(-70).Ticks % TimeSpan.TicksPerMinute)), TimeSpan.Zero);
        var session = await Saved(await AthleteId("athlete-a"), start);
        var exercise = _wearables.PolarExercise(user, "Xk3aP0", start.AddMinutes(4));
        exercise.Remove("heart_rate_zones");
        var garmin = _wearables.GarminWorkout(user, start.AddMinutes(4).AddSeconds(20), zones: StubOpenWearables.GarminZones((120, 95), (300, 114), (600, 133), (900, 152), (720, 171), (480, 190)))["id"]!.ToString()!;
        await _app.Services.GetRequiredService<WatchArchive>().CheckWorkouts(await AthleteId("athlete-a"), TestContext.Current.CancellationToken);

        var page = await Page(browser, $"/sessions/{session}");
        Assert.StartsWith("Séance Garmin Forerunner\u00a0265 de", page.QuerySelector("#effort .effort-watch strong")!.TextContent, StringComparison.Ordinal);
        Assert.Contains(page.QuerySelectorAll("#effort a"), a => a.TextContent == "Choisir une autre séance de montre");
        var list = await Page(browser, $"/sessions/workouts?session={session}");
        Assert.Equal("Associer une séance de montre", list.QuerySelector("h1")!.TextContent);
        Assert.Contains("Séances Polar et Garmin des 30 derniers jours, pas encore associées.", list.QuerySelector("main")!.TextContent, StringComparison.Ordinal);

        await browser.Post("/sessions/workouts?handler=Link", await browser.AntiforgeryToken($"/sessions/workouts?session={session}"), ("workout", (await Workout(garmin)).Id.ToString()), ("session", session.ToString()));

        Assert.Equal(session, (await Workout(garmin)).SessionId);
        Assert.Null((await Workout("Xk3aP0")).SessionId);
        Assert.Single((await Page(browser, "/sessions/workouts")).QuerySelectorAll("main li.card"));
    }

    /// <summary>« Chercher ma séance Polar », as run.js posts it: what the card then holds.</summary>
    private static async Task<IHtmlDocument> Search(HttpClient browser, string run, string token, DateTimeOffset started, DateTimeOffset ended)
    {
        var response = await browser.Post($"{run}?handler=Watch", token, ("startedAt", Ms(started)), ("endedAt", Ms(ended)));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.ReadHtml();
        Assert.Equal("Montre", html.QuerySelector("h2")?.TextContent);
        return html;
    }

    /// <summary>The reads of an athlete's list of Polar workouts.</summary>
    private List<StubOpenWearables.Sent> Lists(Guid user) =>
        [.. _wearables.Requests.Where(r => r.PathAndQuery.StartsWith($"/api/v1/providers/polar/users/{user}/workouts?", StringComparison.Ordinal))];

    /// <summary>A plan of today of a Renfo part, opened to run: its address, its version and a token.</summary>
    private async Task<(string Run, string Version, string Token)> Plan(HttpClient browser)
    {
        string press;
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            press = (await db.Movements.SingleAsync(m => m.NameKey == "devil press", TestContext.Current.CancellationToken)).Id.ToString();
        }

        var local = TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Zone).DateTime;
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", local.AddMinutes(1).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)),
            ("Parts[0].Type", "accessory"), ("Parts[0].Times", "1"),
            ("Parts[0].Movements[0]", press), ("Parts[0].Reps[0]", "12"), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "20"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var run = $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run";
        var page = await Page(browser, run);
        return (run, page.QuerySelector("input[name=version]")!.GetAttribute("value")!, await browser.AntiforgeryToken(run));
    }

    private async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.True(response.StatusCode == HttpStatusCode.OK, string.Join("\n", _app.Logs.Lines.Where(l => l.Contains("xception", StringComparison.Ordinal))));
        return await response.ReadHtml();
    }

    private static async Task Eventually(Func<Task<bool>> condition)
    {
        for (var i = 0; i < 100; i++)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Fail("The condition was not met within 10 s.");
    }

    private TimeZoneInfo Zone => _app.Services.GetRequiredService<ChalkerSettings>().TimeZone;

    /// <summary>« 18 h 05 », in the athletes' zone.</summary>
    private string Spoken(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, Zone).ToString("H' h 'mm", CultureInfo.InvariantCulture);

    private static string Ms(DateTimeOffset at) => at.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);

    /// <summary>Connects Polar as #862 does: a user in Open Wearables, and the connection Chalker remembers.</summary>
    private async Task<Guid> Connected(string subject)
    {
        var user = Guid.NewGuid();
        var now = _app.Time.GetUtcNow();
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set wearables_user_id = {user}, polar_connected_at = {now} where subject = {subject}"));
        _wearables.PolarConnections[user] = ("active", now);
        return user;
    }

    private async Task<Guid> Watches(string subject, bool polar, bool garmin)
    {
        var user = Guid.NewGuid();
        var now = _app.Time.GetUtcNow();
        DateTimeOffset? none = null;
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set wearables_user_id = {user}, polar_connected_at = {(polar ? now : none)}, garmin_connected_at = {(garmin ? now : none)} where subject = {subject}"));
        return user;
    }

    private Task<Guid> AthleteId(string subject) => Query(db => db.Athletes.Where(x => x.Subject == subject).Select(x => x.Id).SingleAsync());

    /// <summary>A done session of one Free-form part, at that instant in the athletes' zone, to the minute.</summary>
    private async Task<Guid> Saved(Guid athlete, DateTimeOffset at)
    {
        await using var db = new ChalkerDbContext(_app.Services.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
        var local = TimeZoneInfo.ConvertTime(at, Zone).DateTime;
        var performed = local.Date.AddHours(local.Hour).AddMinutes(local.Minute);
        var (input, errors) = SessionInput.Validate(performed, null, [new PartFields(PartType.FreeForm, "Hyrox sim")], local.AddHours(2));
        Assert.Empty(errors);
        var session = Session.Create(input!, _app.Time.GetUtcNow());
        db.Sessions.Add(session);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return session.Id;
    }

    private Task<Workout> Workout(string sourceId) =>
        Query(db => db.Workouts.IgnoreQueryFilters().AsNoTracking().SingleAsync(w => w.SourceId == sourceId));

    private Task<List<WearableRecord>> Records() => Query(db => db.WearableRecords.IgnoreQueryFilters().AsNoTracking().ToListAsync());

    private async Task<T> Query<T>(Func<ChalkerDbContext, Task<T>> query)
    {
        using var scope = _app.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }

    private async Task Execute(Func<ChalkerDbContext, Task<int>> command) => await Query(command);
}
