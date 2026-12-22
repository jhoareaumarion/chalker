using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #982, ADR 0062 sections 1 to 3: Garmin's workouts and nights are archived from Open Wearables' common model, then
// drawn into `workouts` and `nights` as Polar's, through a stub of Open Wearables.
public class GarminArchiveTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly object FiveZones = StubOpenWearables.GarminZones((120, 95), (300, 114), (600, 133), (900, 152), (720, 171), (480.4, 190));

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
    public async Task A_workout_and_a_night_are_archived_with_only_what_Chalker_uses_then_drawn()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var start = Ago(2, 18, 5);
        var id = _wearables.GarminWorkout(user, start, zones: FiveZones)["id"]!.ToString()!;
        var night = _wearables.GarminNight(user, Ago(1, 22, 40), Ago(0, 6, 40));

        await Pass();

        Assert.Contains(_wearables.Requests, r => r.PathAndQuery.StartsWith($"/api/v1/users/{user}/events/workouts?", StringComparison.Ordinal) && r.PathAndQuery.Contains("&provider=garmin&include=zones", StringComparison.Ordinal));
        Assert.DoesNotContain(_wearables.Requests, r => r.PathAndQuery.Contains("polar", StringComparison.Ordinal) || r.PathAndQuery.Contains("health-scores", StringComparison.Ordinal) || r.PathAndQuery.Contains("respiratory", StringComparison.Ordinal));
        var records = await Records();
        Assert.Equal([(WearableRecord.Garmin, WearableRecord.Night, night.ToString()), (WearableRecord.Garmin, WearableRecord.Workout, id)], records.OrderBy(r => r.Kind, StringComparer.Ordinal).Select(r => (r.Provider, r.Kind, r.SourceId)));
        Assert.All(records, r => Assert.All(["position", "calories", "steps", "segments", "stages", "efficiency", "respiratory"], word => Assert.DoesNotContain(word, r.Data, StringComparison.Ordinal)));

        var workout = Assert.Single(await Workouts());
        Assert.Equal((WearableRecord.Garmin, id, "strength_training", "Forerunner 265"), (workout.Provider, workout.SourceId, workout.Sport, workout.Device));
        Assert.Equal((start, start.AddMinutes(52), 52 * 60), (workout.StartsAt, workout.EndsAt, workout.DurationSeconds));
        Assert.Equal(((short?)146, (short?)181), (workout.AverageHeartRate, workout.MaximumHeartRate));
        // The 120 s below zone 1 count nowhere.
        Assert.Equal([300, 600, 900, 720, 480], workout.ZoneSeconds!);
        Assert.Equal([(short)95, 114, 133, 152, 171], workout.ZoneLowerLimits!);
        Assert.Equal([(short)114, 133, 152, 171, 190], workout.ZoneUpperLimits!);
        Assert.Null(workout.HeartRate);
        Assert.Null(workout.HeartRateSource);
        var drawn = Assert.Single(await Nights());
        Assert.Equal((WearableRecord.Garmin, 8 * 3600, 48d, 51d), (drawn.Provider, drawn.DurationSeconds, drawn.MeanRmssd!.Value, drawn.MeanHeartRate!.Value));

        // Read again: nothing is added, nothing is said.
        var lines = _app.Logs.Lines.Count(l => l.Contains("Watch archive for athlete", StringComparison.Ordinal));
        _app.Time.Advance(TimeSpan.FromHours(1));
        await Pass();
        Assert.Equal((2, 1, 1), ((await Records()).Count, (await Workouts()).Count, (await Nights()).Count));
        Assert.Equal(lines, _app.Logs.Lines.Count(l => l.Contains("Watch archive for athlete", StringComparison.Ordinal)));
        Assert.Empty(LoggedValues.Stating(_app.Logs.Lines, "146", "181", "48", "51"));
    }

    [Fact]
    public async Task Zones_that_come_after_the_workout_are_taken_during_three_days_and_the_link_stays()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var recent = _wearables.GarminWorkout(user, Ago(1, 18, 5));
        var ignored = _wearables.GarminWorkout(user, Ago(1, 7, 0));
        var old = _wearables.GarminWorkout(user, Ago(6, 18, 5));
        await Pass();
        Assert.All(await Workouts(), w => Assert.Null(w.ZoneSeconds));
        var athlete = await Query(db => db.Athletes.Where(x => x.Subject == "athlete-a").Select(x => x.Id).SingleAsync());
        var (linked, dismissed) = (await Saved(athlete, 1), await Saved(athlete, 1));
        await using (var db = Owned(athlete))
        {
            Assert.True((await db.Workouts.SingleAsync(w => w.SourceId == recent["id"]!.ToString(), TestContext.Current.CancellationToken)).Link(linked));
            (await db.Workouts.SingleAsync(w => w.SourceId == ignored["id"]!.ToString(), TestContext.Current.CancellationToken)).Dismiss(dismissed);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        recent["hr_zones"] = ignored["hr_zones"] = old["hr_zones"] = FiveZones;
        await Pass();

        var workouts = (await Workouts()).ToDictionary(w => w.SourceId);
        Assert.Equal(3, workouts.Count);
        Assert.Equal((600, linked), (workouts[recent["id"]!.ToString()!].ZoneSeconds![1], workouts[recent["id"]!.ToString()!].SessionId));
        Assert.Equal((600, dismissed), (workouts[ignored["id"]!.ToString()!].ZoneSeconds![1], workouts[ignored["id"]!.ToString()!].DismissedSessionId));
        Assert.Null(workouts[old["id"]!.ToString()!].ZoneSeconds);
    }

    [Theory]
    [InlineData("polar")]
    [InlineData("garmin")]
    public async Task A_night_sent_again_under_another_identifier_takes_the_place_of_the_former(string provider)
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a", provider);
        var nights = provider == "garmin" ? _wearables.GarminNights : _wearables.PolarNights;
        Guid Night(DateTimeOffset start, DateTimeOffset end) => provider == "garmin" ? _wearables.GarminNight(user, start, end) : _wearables.PolarNight(user, start, end);
        Night(Ago(1, 22, 40), Ago(0, 4, 40));
        var other = Night(Ago(4, 22, 40), Ago(3, 6, 40));
        await Pass();

        // Open Wearables deletes the former and lists the whole night under a new identifier; it forgot an older one too.
        nights[user].Clear();
        var whole = Night(Ago(1, 22, 40), Ago(0, 6, 40));
        await Pass();

        Assert.Equal(new[] { other.ToString(), whole.ToString() }.Order(), (await Records()).Select(r => r.SourceId).Order());
        var drawn = await Nights();
        Assert.Equal(2, drawn.Count);
        var last = drawn.MaxBy(n => n.WakeDate)!;
        Assert.Equal(8 * 3600, last.DurationSeconds);
        Assert.Equal([whole.ToString()], last.SourceIds);
    }

    [Fact]
    public async Task Garmin_is_not_read_when_disconnected_and_the_reset_deletes_its_data()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.GarminConnections[user] = ("active", null);
        _wearables.GarminWorkout(user, Ago(2, 18, 5));
        _wearables.GarminNight(user, Ago(1, 22, 40), Ago(0, 6, 40));
        await Pass();

        await browser.Post("/profile/garmin/disconnect", await browser.AntiforgeryToken("/profile/garmin/disconnect"));
        _wearables.GarminWorkout(user, Ago(1, 18, 5));
        await Pass();

        Assert.Empty(_wearables.Requests);
        Assert.Equal((2, 1, 1), ((await Records()).Count, (await Workouts()).Count, (await Nights()).Count));

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile/reset"), ("Word", "EFFACER"));
        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Equal((0, 0, 0), ((await Records()).Count, (await Workouts()).Count, (await Nights()).Count));
    }

    [Fact]
    public async Task Each_athlete_receives_only_their_own_workouts_and_a_failure_is_tried_again()
    {
        await _app.SignedInBrowser(StubUser.Member("athlete-a", "Athlete A"));
        await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        var (a, b) = (await Connected("athlete-a"), await Connected("athlete-b"));
        var (ofA, ofB) = (_wearables.GarminWorkout(a, Ago(2, 18, 5))["id"]!.ToString()!, _wearables.GarminWorkout(b, Ago(2, 18, 5))["id"]!.ToString()!);
        _wearables.Faults[$"/api/v1/users/{a}/events"] = StubOpenWearables.Throw;

        await Pass();
        Assert.Equal([ofB], (await Workouts()).Select(w => w.SourceId));

        _wearables.Faults.Clear();
        await Pass();
        var ids = await Query(db => db.Athletes.AsNoTracking().ToDictionaryAsync(x => x.Subject, x => x.Id));
        await using var seenByA = Owned(ids["athlete-a"]);
        Assert.Equal([ofA], await seenByA.Workouts.Select(w => w.SourceId).ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal([ofA], await seenByA.WearableRecords.Select(w => w.SourceId).ToListAsync(TestContext.Current.CancellationToken));
    }

    private DateTimeOffset Ago(int daysAgo, int hour, int minute) =>
        new(_app.Time.GetUtcNow().UtcDateTime.Date.AddDays(-daysAgo).AddHours(hour).AddMinutes(minute), TimeSpan.Zero);

    private async Task Pass()
    {
        _wearables.Clear();
        await _app.Services.GetRequiredService<WatchArchive>().ReadAll(TestContext.Current.CancellationToken);
    }

    private async Task<Guid> Connected(string subject, string provider = "garmin")
    {
        var user = Guid.NewGuid();
        await Query(db => db.Athletes.Where(x => x.Subject == subject).ExecuteUpdateAsync(s => s.SetProperty(x => x.WearablesUserId, user)));
        var now = _app.Time.GetUtcNow();
        await Query(db => provider == "garmin"
            ? db.Athletes.Where(x => x.Subject == subject).ExecuteUpdateAsync(s => s.SetProperty(x => x.GarminConnectedAt, now))
            : db.Athletes.Where(x => x.Subject == subject).ExecuteUpdateAsync(s => s.SetProperty(x => x.PolarConnectedAt, now)));
        return user;
    }

    private async Task<Guid> Saved(Guid athlete, int daysAgo)
    {
        await using var db = Owned(athlete);
        var performed = Ago(daysAgo, 18, 0).DateTime;
        var (input, errors) = SessionInput.Validate(performed, null, [new PartFields(PartType.FreeForm, "Hyrox sim")], performed.AddHours(2));
        Assert.Empty(errors);
        var session = Session.Create(input!, _app.Time.GetUtcNow());
        db.Sessions.Add(session);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return session.Id;
    }

    private ChalkerDbContext Owned(Guid athlete) =>
        new(_app.Services.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));

    private Task<List<WearableRecord>> Records() => Query(db => db.WearableRecords.IgnoreQueryFilters().AsNoTracking().ToListAsync());

    private Task<List<Workout>> Workouts() => Query(db => db.Workouts.IgnoreQueryFilters().AsNoTracking().ToListAsync());

    private Task<List<Night>> Nights() => Query(db => db.Nights.IgnoreQueryFilters().AsNoTracking().ToListAsync());

    private async Task<T> Query<T>(Func<ChalkerDbContext, Task<T>> query)
    {
        using var scope = _app.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }
}

// #982: the shapes of zones and watches, without a database.
public class GarminWorkoutsTests
{
    [Fact]
    public void The_time_above_the_last_limit_is_zone_5_and_a_missing_last_limit_is_the_maximum()
    {
        var above = Draw(StubOpenWearables.GarminZones((10, 95), (20, 114), (30, 133), (40, 152), (50, 171), (60, 190), (5, null)));
        Assert.Equal([20, 30, 40, 50, 65], above.ZoneSeconds!);
        var open = Draw(StubOpenWearables.GarminZones((10, 95), (20, 114), (30, 133), (40, 152), (50, 171), (60, null)));
        Assert.Equal((60, (short)188), (open.ZoneSeconds![4], open.ZoneUpperLimits![4]));
    }

    [Fact]
    public void Any_other_shape_gives_no_zones_rather_than_shifted_ones()
    {
        Assert.All(
            new object?[]
            {
                null,
                "zones",
                new { zones = Array.Empty<object>() },
                // Five entries: zones 0 to 4, or 1 to 5?
                StubOpenWearables.GarminZones((10, 95), (20, 114), (30, 133), (40, 152), (50, 171)),
                // Limits that do not rise, one missing, a negative time.
                StubOpenWearables.GarminZones((10, 95), (20, 114), (30, 114), (40, 152), (50, 171), (60, 190)),
                StubOpenWearables.GarminZones((10, null), (20, 114), (30, 133), (40, 152), (50, 171), (60, 190)),
                StubOpenWearables.GarminZones((10, 95), (20, 114), (-1, 133), (40, 152), (50, 171), (60, 190)),
                // Numbered from 1.
                new { zones = Enumerable.Range(1, 6).Select(i => new { zone = i, seconds = 10, max_bpm = 80 + (i * 18) }) },
            },
            zones => Assert.Null(Draw(zones).ZoneSeconds));
    }

    [Theory]
    [InlineData("Garmin Forerunner 265", "Forerunner 265")]
    [InlineData("fenix8", "fenix8")]
    [InlineData("Garmin", null)]
    [InlineData("unknown", null)]
    [InlineData(" ", null)]
    [InlineData(null, null)]
    public void The_model_is_kept_without_the_brand(string? device, string? kept) => Assert.Equal(kept, Draw(null, device).Device);

    private static Workout Draw(object? zones, string? device = null)
    {
        var data = System.Text.Json.JsonSerializer.Serialize(new { type = "running", duration_seconds = 3000, hr_zones = zones, source = new { device } });
        return GarminWorkouts.Draw(WearableRecord.Receive(WearableRecord.Garmin, WearableRecord.Workout, "x", DateTimeOffset.UnixEpoch, data, DateTimeOffset.UnixEpoch))!;
    }
}
