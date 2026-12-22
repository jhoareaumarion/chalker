using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #907, ADR 0061 sections 2 and 5: the archived nights are drawn into `nights` by the hourly pass of #877, through a
// stub of Open Wearables, and again when their archived row is replaced.
public class NightDrawTests(PostgresServer postgres) : IAsyncLifetime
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
    public async Task A_night_is_drawn_once_right_after_it_is_archived_and_dated_by_the_day_of_waking_up_in_the_athletes_zone()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        // Wakes at 6:50 UTC, 7:50 in Paris; a night that falls asleep at 23:10 in Paris, 22:10 UTC.
        var (start, end) = (Ago(1, 22, 10), Ago(0, 6, 50));
        var id = _wearables.PolarNight(user, start, end, rmssd: 54);
        // Wakes up at 23:30 UTC, already the next day in Paris.
        var late = _wearables.PolarNight(user, Ago(2, 15, 30), Ago(2, 23, 30), rmssd: 40);

        await Pass();

        var nights = (await Nights()).ToDictionary(n => n.SourceIds.Single());
        var night = nights[id.ToString()];
        Assert.Equal((WearableRecord.Polar, DateOnly.FromDateTime(end.UtcDateTime)), (night.Provider, night.WakeDate));
        Assert.Equal((start, end, (int)(end - start).TotalSeconds), (night.StartsAt, night.EndsAt, night.DurationSeconds));
        Assert.Equal(54, night.MeanRmssd);
        Assert.Equal(52, night.MeanHeartRate);
        Assert.Equal(DateOnly.FromDateTime(Ago(1, 0, 0).UtcDateTime), nights[late.ToString()].WakeDate);
        Assert.Contains(_app.Logs.Lines, l => l.Contains("2 nights, 0 workouts drawn, 2 nights drawn", StringComparison.Ordinal));

        _app.Time.Advance(TimeSpan.FromHours(1));
        await Pass();
        Assert.Equal(2, (await Nights()).Count);
        Assert.Empty(LoggedValues.Stating(_app.Logs.Lines, "54", "52", "40"));
    }

    [Fact]
    public async Task A_night_replaced_in_its_first_three_days_is_drawn_again_in_the_same_row()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.PolarNight(user, Ago(1, 22, 10), Ago(0, 6, 50), rmssd: 54);
        await Pass();
        var first = Assert.Single(await Nights());

        // Polar worked the RMSSD out again.
        lock (_wearables.PolarSamples[user])
        {
            _wearables.PolarSamples[user].RemoveAll(s => s.Type == "heart_rate_variability_rmssd");
            _wearables.PolarSamples[user].Add(new(Ago(1, 23, 0), "+01:00", "heart_rate_variability_rmssd", 61));
        }

        _app.Time.Advance(TimeSpan.FromHours(1));
        await Pass();

        var again = Assert.Single(await Nights());
        Assert.Equal((first.Id, 61), (again.Id, again.MeanRmssd));
        Assert.Contains(_app.Logs.Lines, l => l.Contains("1 nights, 0 workouts drawn, 1 nights drawn", StringComparison.Ordinal));
        await Pass();
        Assert.Single(await Nights());
    }

    [Fact]
    public async Task Two_sessions_waking_the_same_day_are_one_night_with_the_sum_of_their_sleep_and_the_means_over_both()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        // 4 h and 3 h 50 of sleep around an hour awake: 48 and 46 samples every five minutes.
        _wearables.PolarNight(user, Ago(1, 22, 0), Ago(0, 2, 0), rmssd: 40);
        _wearables.PolarNight(user, Ago(0, 3, 0), Ago(0, 6, 50), rmssd: 60);

        await Pass();

        var night = Assert.Single(await Nights());
        Assert.Equal(2, night.SourceIds.Length);
        Assert.Equal((Ago(1, 22, 0), Ago(0, 6, 50), 4 * 3600 + (3 * 3600 + 50 * 60)), (night.StartsAt, night.EndsAt, night.DurationSeconds));
        Assert.Equal((48 * 40 + 46 * 60) / 94.0, night.MeanRmssd!.Value, 6);
    }

    [Fact]
    public async Task The_nights_archived_before_are_drawn_also_after_disconnecting_without_naps_and_with_missing_fields_left_null()
    {
        await _app.SignedInBrowser(StubUser.Member());
        await Connected("athlete-a");
        var athlete = await AthleteId("athlete-a");
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set polar_connected_at = null where id = {athlete}"));
        // As #877 archived them: a night without series, a nap, a night with values of the wrong shape, and what is not a night.
        await Archived(athlete, "Bare", Ago(5, 22, 0), """{"sleep":{"id":"Bare","start_time":"{S5}","end_time":"{E5}"},"series":[]}""".Replace("{S5}", Iso(Ago(5, 22, 0))).Replace("{E5}", Iso(Ago(4, 6, 0))));
        await Archived(athlete, "Nap", Ago(4, 13, 0), """{"sleep":{"id":"Nap","start_time":"{S}","end_time":"{E}","is_nap":true,"duration_seconds":1800},"series":[]}""".Replace("{S}", Iso(Ago(4, 13, 0))).Replace("{E}", Iso(Ago(4, 13, 30))));
        await Archived(athlete, "Odd", Ago(3, 22, 0), """{"sleep":{"id":"Odd","start_time":"{S}","end_time":"{E}","duration_seconds":"long","is_nap":"no"},"series":[{"timestamp":"{S}","type":"heart_rate","value":"fast"},{"timestamp":"never","type":"heart_rate","value":60},{"type":"heart_rate_variability_rmssd","value":50},{"timestamp":"{S}","type":"heart_rate","value":250000},5]}""".Replace("{S}", Iso(Ago(3, 22, 0))).Replace("{E}", Iso(Ago(2, 6, 0))));
        await Archived(athlete, "NoEnd", Ago(2, 22, 0), """{"sleep":{"id":"NoEnd","start_time":"x"}}""");
        await Archived(athlete, "NotAnObject", Ago(1, 22, 0), "[]");

        await Pass();

        Assert.Empty(_wearables.Requests);
        var nights = (await Nights()).ToDictionary(n => n.SourceIds.Single());
        Assert.Equal(["Bare", "Odd"], nights.Keys.Order());
        var bare = nights["Bare"];
        Assert.Equal((8 * 3600, (double?)null, (double?)null), (bare.DurationSeconds, bare.MeanRmssd, bare.MeanHeartRate));
        Assert.Equal((8 * 3600, (double?)null, (double?)null), (nights["Odd"].DurationSeconds, nights["Odd"].MeanRmssd, nights["Odd"].MeanHeartRate));
    }

    [Fact]
    public async Task The_nights_stay_after_disconnecting_Polar_and_the_reset_deletes_them_and_names_them()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.PolarNight(user, Ago(2, 22, 10), Ago(1, 6, 50));
        _wearables.PolarNight(user, Ago(1, 22, 10), Ago(0, 6, 50));
        await Pass();

        var disconnect = await browser.Post("/profile/polar/disconnect", await browser.AntiforgeryToken("/profile/polar/disconnect"));
        Assert.Equal(HttpStatusCode.Redirect, disconnect.StatusCode);
        await Pass();
        Assert.Equal(2, (await Nights()).Count);

        var question = (await (await browser.Get("/profile/reset")).ReadHtml()).QuerySelectorAll("#reset-what li").Select(l => l.TextContent.Trim()).ToList();
        Assert.Contains("2 nuits reçues de ta montre", question);

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile/reset"), ("Word", "EFFACER"));
        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Empty(await Nights());
    }

    [Fact]
    public async Task Each_athlete_draws_and_sees_only_their_own_nights()
    {
        await _app.SignedInBrowser(StubUser.Member("isolation-athlete-a", "Athlete A"));
        await _app.SignedInBrowser(StubUser.Member("isolation-athlete-b", "Athlete B"));
        var a = await Connected("isolation-athlete-a");
        await Connected("isolation-athlete-b");
        _wearables.PolarNight(a, Ago(1, 22, 10), Ago(0, 6, 50));
        await Pass();
        var (athleteA, athleteB) = (await AthleteId("isolation-athlete-a"), await AthleteId("isolation-athlete-b"));

        Assert.Equal([athleteA], (await Nights()).Select(n => n.AthleteId));

        var options = _app.Services.GetRequiredService<DbContextOptions<ChalkerDbContext>>();
        await using var seenByB = new ChalkerDbContext(options, CurrentAthlete.For(athleteB));
        Assert.Empty(await seenByB.Nights.ToListAsync(TestContext.Current.CancellationToken));
        var others = await seenByB.Nights.IgnoreQueryFilters().SingleAsync(TestContext.Current.CancellationToken);
        others.Redraw([], Ago(1, 22, 10), Ago(0, 6, 50), 0, null, null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => seenByB.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>A UTC instant <paramref name="daysAgo"/> days before today, at that time of day, to the minute.</summary>
    private DateTimeOffset Ago(int daysAgo, int hour, int minute) =>
        new(_app.Time.GetUtcNow().UtcDateTime.Date.AddDays(-daysAgo).AddHours(hour).AddMinutes(minute), TimeSpan.Zero);

    private static string Iso(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture);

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

    /// <summary>A night archived as #877 keeps it.</summary>
    private async Task Archived(Guid athlete, string id, DateTimeOffset start, string data)
    {
        await using var db = new ChalkerDbContext(_app.Services.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
        db.WearableRecords.Add(WearableRecord.Receive(WearableRecord.Polar, WearableRecord.Night, id, start, data, _app.Time.GetUtcNow()));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private Task<List<Night>> Nights() => Query(db => db.Nights.IgnoreQueryFilters().AsNoTracking().ToListAsync());

    private async Task<T> Query<T>(Func<ChalkerDbContext, Task<T>> query)
    {
        using var scope = _app.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }

    private async Task Execute(Func<ChalkerDbContext, Task<int>> command) => await Query(command);
}
