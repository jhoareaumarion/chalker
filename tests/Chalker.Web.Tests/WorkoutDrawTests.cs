using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #898, ADR 0061 sections 2 and 4: the archived workouts are drawn into `workouts` by the hourly pass of #877, through a
// stub of Open Wearables, and the one that overlaps a done session is proposed to it.
public class WorkoutDrawTests(PostgresServer postgres) : IAsyncLifetime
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
    public async Task A_workout_is_drawn_once_right_after_it_is_archived_with_its_zones_heart_rate_and_source()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var start = Ago(2, 18, 5);
        _wearables.PolarExercise(user, "Xk3aP0", start, minutes: 52, average: 151);

        await Pass();

        var workout = Assert.Single(await Workouts());
        Assert.Equal((WearableRecord.Polar, "Xk3aP0", "generic"), (workout.Provider, workout.SourceId, workout.Sport));
        Assert.Equal((start, start.AddMinutes(52), 52 * 60), (workout.StartsAt, workout.EndsAt, workout.DurationSeconds));
        Assert.Equal(((short?)151, (short?)184, (int?)null), (workout.AverageHeartRate, workout.MaximumHeartRate, workout.DistanceMeters));
        Assert.Equal([480, 600, 900, 650, 492], workout.ZoneSeconds!);
        Assert.Equal([(short)93, 111, 130, 148, 167], workout.ZoneLowerLimits!);
        Assert.Equal([(short)111, 130, 148, 167, 185], workout.ZoneUpperLimits!);
        // 92, 95, 101, 118, 131 then 140, 142.
        Assert.Equal([(short?)107, 141], workout.HeartRate!);
        Assert.Equal(Workout.Chest, workout.HeartRateSource);
        Assert.Null(workout.SessionId);
        Assert.Null(workout.DismissedSessionId);
        Assert.Contains(_app.Logs.Lines, l => l.Contains("1 workouts, 0 nights, 1 workouts drawn", StringComparison.Ordinal));

        _app.Time.Advance(TimeSpan.FromHours(1));
        await Pass();
        Assert.Single(await Workouts());
        Assert.Empty(LoggedValues.Stating(_app.Logs.Lines, "151", "184"));
    }

    [Fact]
    public async Task Without_RR_intervals_the_source_is_unknown_and_the_sport_is_Open_Wearables_type()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.PolarExercise(user, "Tr4il", Ago(3, 7, 0), minutes: 45, strap: false, sport: "RUNNING", detail: "RUNNING_TRAIL", distance: 8421.6);
        _wearables.PolarExercise(user, "Squ4t", Ago(2, 7, 0), sport: "STRENGTH_TRAINING", detail: "SOMETHING_NEW");
        _wearables.PolarExercise(user, "N3w", Ago(1, 7, 0), sport: "PADDLE_TENNIS");

        await Pass();

        var workouts = (await Workouts()).ToDictionary(w => w.SourceId);
        Assert.Equal(("trail_running", (int?)8422, (string?)null), (workouts["Tr4il"].Sport, workouts["Tr4il"].DistanceMeters, workouts["Tr4il"].HeartRateSource));
        Assert.Equal("strength_training", workouts["Squ4t"].Sport);
        Assert.Equal("other", workouts["N3w"].Sport);
    }

    [Fact]
    public async Task The_workouts_archived_before_are_drawn_also_after_disconnecting_and_without_the_pass_through_details()
    {
        await _app.SignedInBrowser(StubUser.Member());
        await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set polar_connected_at = null where id = {athlete}"));
        // As #877 archived them before this story: one without samples nor zones, one with values of the wrong shape, one
        // without a duration.
        await Archived(athlete, "Bare1", Ago(5, 18, 0), """{"id":"Bare1","start_time":"x","duration":"PT1H","sport":"OTHER","detailed_sport_info":"FITNESS_CARDIO"}""");
        await Archived(athlete, "Odd1", Ago(4, 18, 0), """{"duration":"PT30M","heart_rate":{"average":"high","maximum":null},"distance":"far","sport":7,"heart_rate_zones":[{"index":1,"lower-limit":"a"}],"samples":"none"}""");
        await Archived(athlete, "Odd2", Ago(4, 19, 0), """{"duration":"PT30M","heart_rate":12,"heart_rate_zones":{},"samples":[{"sample-type":0,"recording-rate":1,"data":"100,,NaN,abc,104"},{"sample-type":"11","data":""},5]}""");
        await Archived(athlete, "NoTime", Ago(3, 18, 0), """{"id":"NoTime","sport":"RUNNING"}""");
        await Archived(athlete, "NotAnObject", Ago(3, 19, 0), "[]");

        await Pass();

        Assert.Empty(_wearables.Requests);
        var workouts = (await Workouts()).ToDictionary(w => w.SourceId);
        Assert.Equal(["Bare1", "Odd1", "Odd2"], workouts.Keys.Order());
        var bare = workouts["Bare1"];
        Assert.Equal(("cardio_training", Ago(5, 18, 0), Ago(5, 19, 0)), (bare.Sport, bare.StartsAt, bare.EndsAt));
        Assert.Null(bare.ZoneSeconds);
        Assert.Null(bare.HeartRate);
        Assert.Null(bare.HeartRateSource);
        var odd = workouts["Odd1"];
        Assert.Equal(("other", (short?)null, (int?)null), (odd.Sport, odd.AverageHeartRate, odd.DistanceMeters));
        Assert.Null(odd.ZoneSeconds);
        Assert.Null(odd.HeartRate);
        Assert.Equal([(short?)102], workouts["Odd2"].HeartRate!);
        Assert.Null(workouts["Odd2"].HeartRateSource);
    }

    [Fact]
    public async Task The_workout_overlapping_a_done_session_is_proposed_to_it_and_never_to_a_plan_or_after_a_dismissal()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        // 18:05 UTC is 19:05 in Paris, the athletes' zone.
        _wearables.PolarExercise(user, "Xk3aP0", Ago(2, 18, 5));
        _wearables.PolarExercise(user, "Far", Ago(2, 6, 0));
        await Pass();
        var day = DateOnly.FromDateTime(Ago(2, 18, 5).UtcDateTime);
        var done = await Saved(athlete, day, new TimeOnly(19, 0), planned: false);
        var plan = await Saved(athlete, day, new TimeOnly(19, 0), planned: true);

        var proposed = await Proposed(athlete, done);
        Assert.Equal("Xk3aP0", proposed?.SourceId);
        Assert.Null(await Proposed(athlete, plan));
        Assert.Null(await Proposed(athlete, Guid.NewGuid()));

        await Execute(db => db.Database.ExecuteSqlAsync($"update workouts set dismissed_session_id = {done} where source_id = 'Xk3aP0'"));
        Assert.Null(await Proposed(athlete, done));

        // Linked to it: no proposal either; deleting the session unlinks the workout and keeps it.
        await Execute(db => db.Database.ExecuteSqlAsync($"update workouts set dismissed_session_id = null, session_id = {done} where source_id = 'Xk3aP0'"));
        Assert.Null(await Proposed(athlete, done));
        await Execute(db => db.Database.ExecuteSqlAsync($"delete from sessions where id = {done}"));
        var kept = (await Workouts()).Single(w => w.SourceId == "Xk3aP0");
        Assert.Null(kept.SessionId);
    }

    [Fact]
    public async Task The_workouts_stay_after_disconnecting_Polar_and_the_reset_deletes_them_and_names_them()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", Ago(2, 18, 5));
        _wearables.PolarExercise(user, "Bq9mT2", Ago(3, 18, 5));
        await Pass();
        var athlete = await AthleteId("athlete-a");
        var session = await Saved(athlete, DateOnly.FromDateTime(Ago(2, 18, 5).UtcDateTime), new TimeOnly(19, 0), planned: false);
        await Execute(db => db.Database.ExecuteSqlAsync($"update workouts set session_id = {session} where source_id = 'Xk3aP0'"));

        var disconnect = await browser.Post("/profile/polar/disconnect", await browser.AntiforgeryToken("/profile/polar/disconnect"));
        Assert.Equal(HttpStatusCode.Redirect, disconnect.StatusCode);
        await Pass();
        Assert.Equal(2, (await Workouts()).Count);
        Assert.Equal(session, (await Workouts()).Single(w => w.SourceId == "Xk3aP0").SessionId);

        var question = (await (await browser.Get("/profile/reset")).ReadHtml()).QuerySelectorAll("#reset-what li").Select(l => l.TextContent.Trim()).ToList();
        Assert.Contains("2 entraînements reçus de ta montre", question);

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile/reset"), ("Word", "EFFACER"));
        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Empty(await Workouts());
    }

    [Fact]
    public async Task A_workout_stored_without_zones_gets_them_again_from_its_record_and_keeps_its_session()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var start = Ago(2, 18, 5);
        _wearables.PolarExercise(user, "Xk3aP0", start);
        await Pass();
        var athlete = await AthleteId("athlete-a");
        var session = await Saved(athlete, DateOnly.FromDateTime(start.UtcDateTime), new TimeOnly(19, 0), planned: false);
        // As the workout stored before #935: no zones, linked to a session.
        await Execute(db => db.Database.ExecuteSqlAsync($"update workouts set session_id = {session}, zone_seconds = null, zone_lower_limits = null, zone_upper_limits = null where source_id = 'Xk3aP0'"));

        await Pass();

        var workout = Assert.Single(await Workouts());
        Assert.Equal([480, 600, 900, 650, 492], workout.ZoneSeconds!);
        Assert.Equal(session, workout.SessionId);
    }

    [Fact]
    public async Task Each_athlete_draws_and_is_proposed_only_their_own_workouts()
    {
        await _app.SignedInBrowser(StubUser.Member("isolation-athlete-a", "Athlete A"));
        await _app.SignedInBrowser(StubUser.Member("isolation-athlete-b", "Athlete B"));
        var a = await Connected("isolation-athlete-a");
        await Connected("isolation-athlete-b");
        _wearables.PolarExercise(a, "Aa1", Ago(2, 18, 5));
        await Pass();
        var (athleteA, athleteB) = (await AthleteId("isolation-athlete-a"), await AthleteId("isolation-athlete-b"));
        var day = DateOnly.FromDateTime(Ago(2, 18, 5).UtcDateTime);
        var sessionB = await Saved(athleteB, day, new TimeOnly(19, 0), planned: false);
        var sessionA = await Saved(athleteA, day, new TimeOnly(19, 0), planned: false);

        Assert.Equal([athleteA], (await Workouts()).Select(w => w.AthleteId));
        Assert.Null(await Proposed(athleteB, sessionB));
        Assert.Null(await Proposed(athleteB, sessionA));
        Assert.NotNull(await Proposed(athleteA, sessionA));

        var options = _app.Services.GetRequiredService<DbContextOptions<ChalkerDbContext>>();
        await using var seenByB = new ChalkerDbContext(options, CurrentAthlete.For(athleteB));
        Assert.Empty(await seenByB.Workouts.ToListAsync(TestContext.Current.CancellationToken));
        var others = await seenByB.Workouts.IgnoreQueryFilters().SingleAsync(TestContext.Current.CancellationToken);
        others.SetHeartRateSource(Workout.Wrist);
        await Assert.ThrowsAsync<InvalidOperationException>(() => seenByB.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>A UTC instant <paramref name="daysAgo"/> days before today, at that time of day, to the minute.</summary>
    private DateTimeOffset Ago(int daysAgo, int hour, int minute) =>
        new(_app.Time.GetUtcNow().UtcDateTime.Date.AddDays(-daysAgo).AddHours(hour).AddMinutes(minute), TimeSpan.Zero);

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

    /// <summary>A workout archived as #877 keeps it.</summary>
    private async Task Archived(Guid athlete, string id, DateTimeOffset start, string data)
    {
        await using var db = Owned(athlete);
        db.WearableRecords.Add(WearableRecord.Receive(WearableRecord.Polar, WearableRecord.Workout, id, start, data, _app.Time.GetUtcNow()));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A session of one Free-form part on that day, at that wall-clock time.</summary>
    private async Task<Guid> Saved(Guid athlete, DateOnly day, TimeOnly at, bool planned)
    {
        await using var db = Owned(athlete);
        var performed = day.ToDateTime(at);
        var now = planned ? performed.AddDays(-1) : performed.AddHours(2);
        var (input, errors) = SessionInput.Validate(performed, null, [new PartFields(PartType.FreeForm, "Hyrox sim")], now, planned: planned);
        Assert.Empty(errors);
        var session = Session.Create(input!, _app.Time.GetUtcNow());
        db.Sessions.Add(session);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return session.Id;
    }

    private async Task<Workout?> Proposed(Guid athlete, Guid session)
    {
        await using var db = Owned(athlete);
        return await db.ProposedWorkout(session, Clock.ZoneOf(null, _app.Services.GetRequiredService<ChalkerSettings>().TimeZone));
    }

    private ChalkerDbContext Owned(Guid athlete) =>
        new(_app.Services.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));

    private Task<List<Workout>> Workouts() => Query(db => db.Workouts.IgnoreQueryFilters().AsNoTracking().ToListAsync());

    private async Task<T> Query<T>(Func<ChalkerDbContext, Task<T>> query)
    {
        using var scope = _app.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }

    private async Task Execute(Func<ChalkerDbContext, Task<int>> command) => await Query(command);
}
