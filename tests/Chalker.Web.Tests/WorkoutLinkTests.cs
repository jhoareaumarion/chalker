using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #902, ADR 0061 section 4: a watch's workout is proposed to the done session it overlaps, on its card and its page; the
// athlete links it, ignores it, chooses another from the list or makes a session of a cardio workout, and can dissociate
// it. The workouts come from the stub of Open Wearables, drawn by the hourly pass.
public class WorkoutLinkTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Workouts = "/sessions/workouts";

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
    public async Task The_workout_at_the_same_time_is_proposed_on_the_card_and_the_page_and_linked_from_the_card()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", Ago(1, 18, 5), minutes: 52, average: 131);
        await Pass();
        var session = await Saved(athlete, 1, new TimeOnly(18, 0));

        var page = await Page(browser, $"/sessions/{session}");
        Assert.Equal("Séance Polar de 18 h 05, 52 min\u202f: l’associer\u202f?", page.QuerySelector("#effort .effort-watch strong")?.TextContent);
        Assert.Equal("Entraînement · moyenne 131 bpm", page.QuerySelector("#effort .effort-watch p.muted")?.TextContent);
        Assert.Equal($"{Workouts}?session={session}", page.QuerySelector("#effort .effort-watch a")?.GetAttribute("href"));
        var card = await Page(browser, "/sessions");
        var offer = card.QuerySelector($"#session-{session} .watch-offer");
        Assert.NotNull(offer);
        Assert.Equal("Associer la séance Polar de 18 h 05 à Libre", offer.QuerySelector("button")?.GetAttribute("aria-label"));

        var linked = await browser.Post($"{Workouts}?handler=Link", await browser.AntiforgeryToken("/sessions"), ("workout", (await Workout("Xk3aP0")).Id.ToString()), ("session", session.ToString()), ("from", "list"));
        Assert.Equal(HttpStatusCode.Redirect, linked.StatusCode);
        Assert.Equal($"/sessions#session-{session}", linked.Headers.Location?.OriginalString);
        Assert.Equal(session, (await Workout("Xk3aP0")).SessionId);

        Assert.Null((await Page(browser, "/sessions")).QuerySelector($"#session-{session} .watch-offer"));
        var watch = (await Page(browser, $"/sessions/{session}")).QuerySelector("#effort .effort-watch");
        Assert.Equal("Montre", watch?.QuerySelector("h3")?.TextContent);
        Assert.Equal("Polar · 18:05 – 18:57 · 52 min", watch?.QuerySelector("p.muted")?.TextContent);
        Assert.Contains("Dissocier", watch?.QuerySelector("button")?.TextContent, StringComparison.Ordinal);
        // No health value is logged (ADR 0057): the mean heart rate, once the identifiers and the timings of requests are left out (#922).
        Assert.DoesNotContain(
            _app.Logs.Lines.Where(l => !l.Contains("Chalker.Request", StringComparison.Ordinal)),
            l => System.Text.RegularExpressions.Regex.IsMatch(System.Text.RegularExpressions.Regex.Replace(l, "[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}", ""), @"\b131\b"));
    }

    [Fact]
    public async Task An_ignored_proposal_is_not_made_again_and_the_workout_stays_in_the_list()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", Ago(1, 7, 5));
        await Pass();
        var session = await Saved(athlete, 1, new TimeOnly(8, 0));
        Assert.NotNull((await Page(browser, "/")).QuerySelector($"#session-{session} .watch-offer"));

        var ignored = await browser.Post($"{Workouts}?handler=Ignore", await browser.AntiforgeryToken("/"), ("workout", (await Workout("Xk3aP0")).Id.ToString()), ("session", session.ToString()), ("from", "home"));
        Assert.Equal("/", ignored.Headers.Location?.OriginalString);

        Assert.Null((await Page(browser, "/")).QuerySelector($"#session-{session} .watch-offer"));
        var effort = (await Page(browser, $"/sessions/{session}")).QuerySelector("#effort .effort-watch");
        Assert.Equal("Associer une séance Polar", effort?.TextContent.Trim());
        var list = await Page(browser, $"{Workouts}?session={session}");
        Assert.Single(list.QuerySelectorAll("main li.card"));
    }

    [Fact]
    public async Task The_list_holds_the_workouts_not_linked_of_the_last_30_days_and_links_the_one_chosen()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        _wearables.PolarExercise(user, "Run1", Ago(4, 7, 5), minutes: 31, average: 156, sport: "RUNNING", distance: 5812);
        _wearables.PolarExercise(user, "Wod1", Ago(2, 13, 20), minutes: 48, average: 128);
        _wearables.PolarExercise(user, "Old1", Ago(31, 10, 0));
        _wearables.PolarExercise(user, "Taken", Ago(3, 10, 0));
        await Pass();
        var other = await Saved(athlete, 3, new TimeOnly(10, 0));
        await Link("Taken", other);
        // Typed for 10:00, done at 13:20: nothing overlaps, nothing is proposed.
        var session = await Saved(athlete, 2, new TimeOnly(10, 0));
        Assert.Equal("Associer une séance Polar", (await Page(browser, $"/sessions/{session}")).QuerySelector("#effort .effort-watch")?.TextContent.Trim());

        var list = await Page(browser, $"{Workouts}?session={session}");
        Assert.Equal("Associer une séance Polar", list.QuerySelector("h1")?.TextContent);
        var rows = list.QuerySelectorAll("main li.card").Select(li => li.QuerySelectorAll("p").Select(p => p.TextContent.Trim()).ToList()).ToList();
        Assert.Equal(
            [["13:20 · Entraînement", "48 min · moyenne 128 bpm"], ["07:05 · Course à pied", "31 min · 5,8 km · moyenne 156 bpm"]],
            rows);
        Assert.Equal(2, list.QuerySelectorAll("main li.day-sep").Length);
        Assert.Single(list.QuerySelectorAll("main button[formaction*='Create']"));

        var linked = await browser.Post($"{Workouts}?handler=Link", await browser.AntiforgeryToken($"{Workouts}?session={session}"), ("workout", (await Workout("Wod1")).Id.ToString()), ("session", session.ToString()));
        Assert.Equal($"/sessions/{session}#effort", linked.Headers.Location?.OriginalString);
        Assert.Equal(session, (await Workout("Wod1")).SessionId);
        // Linked, the session no longer opens the list; the workout is no longer in it.
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Get($"{Workouts}?session={session}")).StatusCode);
        Assert.Single((await Page(browser, Workouts)).QuerySelectorAll("main li.card"));
    }

    [Fact]
    public async Task One_workout_per_session_and_one_session_per_workout_in_the_database_too()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        _wearables.PolarExercise(user, "First", Ago(2, 10, 0));
        _wearables.PolarExercise(user, "Second", Ago(2, 12, 0));
        await Pass();
        var session = await Saved(athlete, 2, new TimeOnly(10, 0));
        var another = await Saved(athlete, 2, new TimeOnly(12, 0));
        await Link("First", session);
        var token = await browser.AntiforgeryToken("/sessions");

        await browser.Post($"{Workouts}?handler=Link", token, ("workout", (await Workout("Second")).Id.ToString()), ("session", session.ToString()));
        await browser.Post($"{Workouts}?handler=Link", token, ("workout", (await Workout("First")).Id.ToString()), ("session", another.ToString()));

        Assert.Equal(session, (await Workout("First")).SessionId);
        Assert.Null((await Workout("Second")).SessionId);
        Assert.Equal("23505", (await Assert.ThrowsAsync<Npgsql.PostgresException>(() => Link("Second", session))).SqlState);
    }

    [Fact]
    public async Task Dissociating_deletes_nothing_keeps_the_link_through_a_change_of_time_and_works_after_disconnecting()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", Ago(1, 18, 5));
        await Pass();
        var session = await Saved(athlete, 1, new TimeOnly(18, 0));
        await Link("Xk3aP0", session);

        // A change of date and time keeps the link: the athlete confirmed it.
        await using (var db = Owned(athlete))
        {
            var saved = await db.Sessions.Include(s => s.Parts).SingleAsync(s => s.Id == session, TestContext.Current.CancellationToken);
            var (input, errors) = SessionInput.Validate(saved.PerformedOn.AddDays(-1).ToDateTime(new TimeOnly(7, 0)), null, [new PartFields(PartType.FreeForm, "Hyrox sim")], _app.Time.GetUtcNow().UtcDateTime);
            Assert.Empty(errors);
            saved.Replace(input!, _app.Time.GetUtcNow());
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(session, (await Workout("Xk3aP0")).SessionId);

        await browser.Post("/profile/polar/disconnect", await browser.AntiforgeryToken("/profile/polar/disconnect"));
        var page = await Page(browser, $"/sessions/{session}");
        Assert.Equal("Montre", page.QuerySelector("#effort .effort-watch h3")?.TextContent);

        var unlinked = await browser.Post($"{Workouts}?handler=Unlink", await browser.AntiforgeryToken($"/sessions/{session}"), ("session", session.ToString()));
        Assert.Equal($"/sessions/{session}#effort", unlinked.Headers.Location?.OriginalString);
        var workout = await Workout("Xk3aP0");
        Assert.Equal(((Guid?)null, (Guid?)session), (workout.SessionId, workout.DismissedSessionId));
        page = await Page(browser, $"/sessions/{session}");
        Assert.Equal("Séance Polar dissociée.", page.QuerySelector("#effort [role=status]")?.TextContent.Trim());
        // Without a watch app connected, nothing else about watches shows.
        Assert.Null(page.QuerySelector("#effort .effort-watch"));
    }

    [Fact]
    public async Task Without_a_watch_app_connected_nothing_is_proposed_nor_offered()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", Ago(1, 18, 5), sport: "RUNNING");
        await Pass();
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set polar_connected_at = null where id = {athlete}"));
        var session = await Saved(athlete, 1, new TimeOnly(18, 0));

        Assert.Null((await Page(browser, $"/sessions/{session}")).QuerySelector(".effort-watch"));
        Assert.Null((await Page(browser, "/sessions")).QuerySelector(".watch-offer"));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get(Workouts)).StatusCode);
        var token = await browser.AntiforgeryToken("/sessions");
        var id = (await Workout("Xk3aP0")).Id.ToString();
        Assert.Equal(HttpStatusCode.NotFound, (await browser.Post($"{Workouts}?handler=Link", token, ("workout", id), ("session", session.ToString()))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.Post($"{Workouts}?handler=Create", token, ("workout", id))).StatusCode);
        Assert.Null((await Workout("Xk3aP0")).SessionId);
    }

    [Fact]
    public async Task A_cardio_workout_becomes_a_done_session_at_its_start_linked_to_it_and_its_rating_is_asked()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.PolarExercise(user, "Row1", Ago(5, 12, 30), minutes: 20, sport: "OTHER", detail: "FITNESS_INDOOR_ROWING", distance: 4812);
        _wearables.PolarExercise(user, "Wod1", Ago(4, 12, 30));
        await Pass();
        var token = await browser.AntiforgeryToken(Workouts);

        var refused = await browser.Post($"{Workouts}?handler=Create", token, ("workout", (await Workout("Wod1")).Id.ToString()));
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        var created = await browser.Post($"{Workouts}?handler=Create", token, ("workout", (await Workout("Row1")).Id.ToString()));

        var session = (await Workout("Row1")).SessionId;
        Assert.NotNull(session);
        Assert.Equal($"/sessions/{session}/rpe", created.Headers.Location?.OriginalString);
        var saved = await Query(db => db.Sessions.IgnoreQueryFilters().Include(s => s.Parts).SingleAsync(s => s.Id == session));
        Assert.Equal((Today().AddDays(-5), new TimeOnly(12, 30), false, (short?)null), (saved.PerformedOn, saved.PerformedAt, saved.IsPlanned, saved.Rpe));
        var part = Assert.IsType<FreeFormPart>(Assert.Single(saved.Parts));
        Assert.Equal("Rameur, 4,8 km", part.Description);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get($"/sessions/{session}/rpe")).StatusCode);

        // Twice: the same session, not a second one.
        var again = await browser.Post($"{Workouts}?handler=Create", token, ("workout", (await Workout("Row1")).Id.ToString()));
        Assert.Equal($"/sessions/{session}", again.Headers.Location?.OriginalString);
        Assert.Equal(1, await Query(db => db.Sessions.IgnoreQueryFilters().CountAsync()));
    }

    [Fact]
    public async Task An_athlete_can_never_link_ignore_dissociate_or_create_from_another_athletes_workout_or_session()
    {
        await _app.SignedInBrowser(StubUser.Member("isolation-athlete-a", "Athlete A"));
        await _app.SignedInBrowser(StubUser.Member("isolation-athlete-b", "Athlete B"));
        var a = await Connected("isolation-athlete-a");
        var b = await Connected("isolation-athlete-b");
        var (athleteA, athleteB) = (await AthleteId("isolation-athlete-a"), await AthleteId("isolation-athlete-b"));
        _wearables.PolarExercise(a, "Linked", Ago(1, 18, 5), sport: "RUNNING");
        _wearables.PolarExercise(a, "Free", Ago(2, 18, 5), sport: "RUNNING");
        _wearables.PolarExercise(b, "Mine", Ago(3, 18, 5), sport: "RUNNING");
        await Pass();

        await _app.AssertOnlyTheOwnerCanReach(async _ =>
        {
            var linkedTo = await Saved(athleteA, 1, new TimeOnly(18, 0));
            var free = await Saved(athleteA, 2, new TimeOnly(18, 0));
            var own = await Saved(athleteB, 3, new TimeOnly(18, 0));
            await Link("Linked", linkedTo);
            var (linked, other, mine) = ((await Workout("Linked")).Id, (await Workout("Free")).Id, (await Workout("Mine")).Id);
            return new IsolationCase(
                [
                    (HttpMethod.Get, $"{Workouts}?session={free}"),
                    (HttpMethod.Post, $"{Workouts}?handler=Link&workout={other}&session={own}"),
                    (HttpMethod.Post, $"{Workouts}?handler=Link&workout={mine}&session={free}"),
                    (HttpMethod.Post, $"{Workouts}?handler=Ignore&workout={other}&session={free}"),
                    (HttpMethod.Post, $"{Workouts}?handler=Ignore&workout={mine}&session={free}"),
                    (HttpMethod.Post, $"{Workouts}?handler=Unlink&session={linkedTo}"),
                    (HttpMethod.Post, $"{Workouts}?handler=Create&workout={other}"),
                ],
                async browserA =>
                {
                    var workouts = (await Query(db => db.Workouts.IgnoreQueryFilters().AsNoTracking().ToListAsync())).ToDictionary(w => w.SourceId);
                    Assert.Equal((linkedTo, (Guid?)null), (workouts["Linked"].SessionId, workouts["Linked"].DismissedSessionId));
                    Assert.Equal(((Guid?)null, (Guid?)null), (workouts["Free"].SessionId, workouts["Free"].DismissedSessionId));
                    Assert.Equal(((Guid?)null, (Guid?)null), (workouts["Mine"].SessionId, workouts["Mine"].DismissedSessionId));
                    Assert.Equal(3, await Query(db => db.Sessions.IgnoreQueryFilters().CountAsync()));
                    Assert.Equal(["Free"], (await Page(browserA, Workouts)).QuerySelectorAll("main li.card").Select(_ => "Free"));
                });
        });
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

    /// <summary>The instant <paramref name="daysAgo"/> days before today, at that wall-clock time in the athletes' zone.</summary>
    private DateTimeOffset Ago(int daysAgo, int hour, int minute)
    {
        var local = Today().AddDays(-daysAgo).ToDateTime(new TimeOnly(hour, minute));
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

    private Task Link(string sourceId, Guid session) =>
        Execute(db => db.Database.ExecuteSqlAsync($"update workouts set session_id = {session} where source_id = {sourceId}"));

    private Task<Workout> Workout(string sourceId) =>
        Query(db => db.Workouts.IgnoreQueryFilters().AsNoTracking().SingleAsync(w => w.SourceId == sourceId));

    private ChalkerDbContext Owned(Guid athlete) =>
        new(_app.Services.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));

    private async Task<T> Query<T>(Func<ChalkerDbContext, Task<T>> query)
    {
        using var scope = _app.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }

    private async Task Execute(Func<ChalkerDbContext, Task<int>> command) => await Query(command);
}
