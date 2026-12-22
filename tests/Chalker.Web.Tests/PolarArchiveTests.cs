using System.Net;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #877: the raw Polar workouts and nights are archived as they arrive, through a stub of Open Wearables. The pass the
// hosted service runs every hour is called directly.
public class PolarArchiveTests(PostgresServer postgres) : IAsyncLifetime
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
    public async Task The_service_runs_its_first_pass_soon_after_the_start_without_waiting_for_the_hour()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", Ago(2, 18, 5));
        _wearables.Clear();

        // A service of its own, started once the athlete is connected: the one the application runs has waited a day.
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Chalker:Wearables:FirstPassDelay"] = "00:00:01" }).Build();
        using var service = ActivatorUtilities.CreateInstance<PolarArchive>(_app.Services, configuration);
        await service.StartAsync(TestContext.Current.CancellationToken);
        for (var i = 0; i < 100 && (await Records()).Count == 0; i++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        await service.StopAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["Xk3aP0"], (await Records()).Select(r => r.SourceId));
    }

    [Fact]
    public async Task The_first_pass_keeps_the_workouts_with_their_samples_and_zones_without_the_route_and_the_nights_with_their_values()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var wod = Ago(2, 18, 5);
        _wearables.PolarExercise(user, "Xk3aP0", wod);
        _wearables.PolarExercise(user, "Bq9mT2", Ago(20, 7, 30), minutes: 35);
        var night = _wearables.PolarNight(user, Ago(1, 22, 40), Ago(0, 6, 50));
        _wearables.PolarNight(user, Ago(29, 23, 0), Ago(28, 7, 0));
        // Older than the 30 days read.
        _wearables.PolarNight(user, Ago(40, 23, 0), Ago(39, 7, 0));

        await Archive();

        var detail = _wearables.Requests.Where(r => r.PathAndQuery.StartsWith($"/api/v1/providers/polar/users/{user}/workouts/", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, detail.Count);
        Assert.All(detail, r => Assert.EndsWith("?samples=true&zones=true&route=false", r.PathAndQuery, StringComparison.Ordinal));
        Assert.Contains(_wearables.Requests, r => r.PathAndQuery == $"/api/v1/providers/polar/users/{user}/workouts?samples=false&zones=false&route=false");
        Assert.All(_wearables.Requests, r => Assert.Equal(StubOpenWearables.Key, r.Key));

        var records = await Records();
        var workouts = records.Where(r => r.Kind == WearableRecord.Workout).ToList();
        Assert.Equal(["Bq9mT2", "Xk3aP0"], workouts.Select(r => r.SourceId).Order());
        var kept = workouts.Single(r => r.SourceId == "Xk3aP0");
        Assert.Equal((WearableRecord.Polar, wod), (kept.Provider, kept.StartsAt));
        using (var json = JsonDocument.Parse(kept.Data))
        {
            Assert.True(json.RootElement.TryGetProperty("samples", out _));
            Assert.True(json.RootElement.TryGetProperty("heart_rate_zones", out var zones));
            Assert.Equal(167, zones[4].GetProperty("lower_limit").GetInt32());
            Assert.False(json.RootElement.TryGetProperty("route", out _));
        }

        var nights = records.Where(r => r.Kind == WearableRecord.Night).ToList();
        Assert.Equal(2, nights.Count);
        var last = nights.Single(r => r.SourceId == night.ToString());
        Assert.Equal(Ago(1, 22, 40), last.StartsAt);
        using (var json = JsonDocument.Parse(last.Data))
        {
            Assert.Equal(night.ToString(), json.RootElement.GetProperty("sleep").GetProperty("id").GetString());
            var series = json.RootElement.GetProperty("series").EnumerateArray().ToList();
            // From 22:40 to 6:50, every five minutes: 98 instants, three values each.
            Assert.Equal(98 * 3, series.Count);
            Assert.Equal(["heart_rate", "heart_rate_variability_rmssd", "respiratory_rate"], series.Select(s => s.GetProperty("type").GetString()).Distinct().Order());
        }

        var read = _wearables.Requests.Single(r => r.PathAndQuery.Contains("/events/sleep", StringComparison.Ordinal));
        Assert.Contains("&provider=polar", read.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains(_app.Logs.Lines, l => l.Contains("Polar archive for athlete", StringComparison.Ordinal) && l.Contains("2 workouts, 2 nights", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_workout_is_read_once_and_only_the_recent_nights_are_read_again_and_replaced()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", Ago(2, 18, 5));
        var recent = _wearables.PolarNight(user, Ago(1, 22, 40), Ago(0, 6, 50), rmssd: 54);
        _wearables.PolarNight(user, Ago(10, 23, 0), Ago(9, 7, 0));
        await Archive();
        var first = (await Records()).Single(r => r.SourceId == recent.ToString()).FetchedAt;

        // A new workout; the values of the recent night change, Polar having worked them out again.
        _wearables.PolarExercise(user, "Zr7uY1", Ago(0, 7, 0).AddMinutes(-60));
        lock (_wearables.PolarSamples[user])
        {
            _wearables.PolarSamples[user].RemoveAll(s => s.Type == "heart_rate_variability_rmssd" && s.Timestamp >= Ago(1, 22, 40));
            _wearables.PolarSamples[user].Add(new(Ago(1, 23, 0), "+01:00", "heart_rate_variability_rmssd", 61));
        }

        _app.Time.Advance(TimeSpan.FromHours(1));
        await Archive();

        Assert.Single(_wearables.Requests, r => r.PathAndQuery.Contains("/workouts/", StringComparison.Ordinal));
        Assert.Contains(_wearables.Requests, r => r.PathAndQuery.Contains("/workouts/Zr7uY1?", StringComparison.Ordinal));
        // The older night is not read again: one series read, for the recent night.
        Assert.Single(_wearables.Requests, r => r.PathAndQuery.Contains("/timeseries?", StringComparison.Ordinal));
        var records = await Records();
        Assert.Equal(4, records.Count);
        var replaced = records.Single(r => r.SourceId == recent.ToString());
        Assert.True(replaced.FetchedAt > first);
        Assert.Contains("61", replaced.Data, StringComparison.Ordinal);

        // Nothing changed: nothing replaced, nothing logged.
        var lines = _app.Logs.Lines.Count(l => l.Contains("Polar archive for athlete", StringComparison.Ordinal));
        await Archive();
        Assert.Equal(lines, _app.Logs.Lines.Count(l => l.Contains("Polar archive for athlete", StringComparison.Ordinal)));
        Assert.Equal(replaced.FetchedAt, (await Records()).Single(r => r.SourceId == recent.ToString()).FetchedAt);
    }

    [Fact]
    public async Task Only_the_athletes_with_Polar_connected_are_read()
    {
        await _app.SignedInBrowser(StubUser.Member("athlete-a", "Athlete A"));
        await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        var user = Guid.NewGuid();
        // Withings only.
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set wearables_user_id = {user}, withings_connected_at = now() where subject = 'athlete-b'"));
        _wearables.PolarExercise(user, "Xk3aP0", Ago(2, 18, 5));

        await Archive();

        Assert.Empty(_wearables.Requests);
        Assert.Empty(await Records());
    }

    [Theory]
    [InlineData("throw")]
    [InlineData("500")]
    public async Task One_athletes_failure_does_not_stop_the_others_and_the_next_pass_tries_again(string failure)
    {
        await _app.SignedInBrowser(StubUser.Member("athlete-a", "Athlete A"));
        await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        var (a, b) = (await Connected("athlete-a"), await Connected("athlete-b"));
        _wearables.PolarExercise(a, "Aa1", Ago(2, 18, 5), average: 151);
        _wearables.PolarNight(a, Ago(1, 22, 40), Ago(0, 6, 50), rmssd: 47.25);
        _wearables.PolarExercise(b, "Bb1", Ago(3, 18, 5));
        _wearables.PolarNight(b, Ago(1, 23, 0), Ago(0, 7, 0));
        _wearables.Faults[$"/api/v1/providers/polar/users/{a}"] = failure == "throw" ? StubOpenWearables.Throw : () => new HttpResponseMessage(HttpStatusCode.InternalServerError);
        _wearables.Faults[$"/api/v1/users/{a}/events"] = failure == "throw" ? StubOpenWearables.Throw : () => new HttpResponseMessage(HttpStatusCode.InternalServerError);

        await Archive();

        Assert.Equal(2, (await Records()).Count);
        Assert.Contains(_app.Logs.Lines, l => l.Contains("Open Wearables did not read the Polar workouts", StringComparison.Ordinal));

        _wearables.Faults.Clear();
        await Archive();

        Assert.Equal(4, (await Records()).Count);
        Assert.Empty(LoggedValues.Stating(_app.Logs.Lines, "151", "47.25", "47,25"));
    }

    [Fact]
    public async Task The_archive_stays_after_disconnecting_Polar_and_the_reset_deletes_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.PolarExercise(user, "Xk3aP0", Ago(2, 18, 5));
        _wearables.PolarNight(user, Ago(1, 22, 40), Ago(0, 6, 50));
        await Archive();

        var disconnect = await browser.Post("/profile/polar/disconnect", await browser.AntiforgeryToken("/profile/polar/disconnect"));
        Assert.Equal("/profile?polar=disconnected", disconnect.Headers.Location!.OriginalString);
        _wearables.PolarExercise(user, "Zr7uY1", Ago(0, 7, 0).AddMinutes(-60));
        await Archive();

        Assert.Empty(_wearables.Requests);
        Assert.Equal(2, (await Records()).Count);

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile/reset"), ("Word", "EFFACER"));
        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Empty(await Records());
    }

    [Fact]
    public async Task Each_athlete_receives_only_their_own_data_and_sees_no_other_archive()
    {
        await _app.SignedInBrowser(StubUser.Member("isolation-athlete-a", "Athlete A"));
        await _app.SignedInBrowser(StubUser.Member("isolation-athlete-b", "Athlete B"));
        var (a, b) = (await Connected("isolation-athlete-a"), await Connected("isolation-athlete-b"));
        _wearables.PolarExercise(a, "Aa1", Ago(2, 18, 5));
        _wearables.PolarNight(b, Ago(1, 22, 40), Ago(0, 6, 50));

        await Archive();

        var ids = await Query(db => db.Athletes.AsNoTracking().Where(x => x.Subject.StartsWith("isolation-athlete-")).ToDictionaryAsync(x => x.Subject, x => x.Id));
        var all = await Records();
        Assert.Equal([(ids["isolation-athlete-b"], WearableRecord.Night), (ids["isolation-athlete-a"], WearableRecord.Workout)], all.Select(r => (r.AthleteId, r.Kind)).OrderBy(r => r.Kind, StringComparer.Ordinal));

        var options = _app.Services.GetRequiredService<DbContextOptions<ChalkerDbContext>>();
        await using var seenByA = new ChalkerDbContext(options, CurrentAthlete.For(ids["isolation-athlete-a"]));
        Assert.Equal([WearableRecord.Workout], await seenByA.WearableRecords.Select(r => r.Kind).ToListAsync(TestContext.Current.CancellationToken));
        var others = await seenByA.WearableRecords.IgnoreQueryFilters().Where(r => r.AthleteId == ids["isolation-athlete-b"]).SingleAsync(TestContext.Current.CancellationToken);
        others.Replace(others.StartsAt, "{}", _app.Time.GetUtcNow());
        await Assert.ThrowsAsync<InvalidOperationException>(() => seenByA.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>A UTC instant <paramref name="daysAgo"/> days before today, at that time of day, to the minute.</summary>
    private DateTimeOffset Ago(int daysAgo, int hour, int minute) =>
        new(_app.Time.GetUtcNow().UtcDateTime.Date.AddDays(-daysAgo).AddHours(hour).AddMinutes(minute), TimeSpan.Zero);

    private async Task Archive()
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

    private Task<List<WearableRecord>> Records() => Query(db => db.WearableRecords.IgnoreQueryFilters().AsNoTracking().ToListAsync());

    private async Task<T> Query<T>(Func<ChalkerDbContext, Task<T>> query)
    {
        using var scope = _app.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }

    private async Task Execute(Func<ChalkerDbContext, Task<int>> command) => await Query(command);
}
