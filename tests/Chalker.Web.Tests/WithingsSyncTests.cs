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

// #833, ADR 0058: the weigh-ins of Withings arrive through a stub of Open Wearables. The pass the hosted service runs
// every 15 minutes is called directly.
public class WithingsSyncTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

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
    public async Task The_weigh_ins_of_the_last_90_days_arrive_with_their_composition_and_are_marked_Withings()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var latest = Instant(1, 6, 42);
        _wearables.WeighIn(user, latest, 74.52, fat: 11.9, muscle: 59.48);
        _wearables.WeighIn(user, Instant(3, 18, 10), 61.35, fat: 15.2, muscle: 43.81);
        _wearables.WeighIn(user, Instant(89, 6, 38), 75.8);
        _wearables.WeighIn(user, Instant(120, 6, 0), 77);

        await Sync();

        var read = _wearables.Requests.Single();
        var query = System.Web.HttpUtility.ParseQueryString(new Uri(StubOpenWearables.BaseUrl + read.PathAndQuery).Query);
        Assert.StartsWith($"/api/v1/users/{user}/timeseries?", read.PathAndQuery, StringComparison.Ordinal);
        Assert.Equal(StubOpenWearables.Key, read.Key);
        Assert.Equal(["weight", "body_fat_mass", "skeletal_muscle_mass"], query.GetValues("types")!);
        Assert.Equal(("withings", "1000"), (query["provider"], query["limit"]));
        Assert.Equal(_app.Time.GetUtcNow().AddDays(-WithingsSync.Days), DateTimeOffset.Parse(query["start_time"]!, CultureInfo.InvariantCulture), TimeSpan.FromSeconds(1));

        var weights = await Weights();
        Assert.Equal(3, weights.Count);
        Assert.All(weights, w => Assert.Equal(BodyWeight.Withings, w.Source));
        var first = weights.Single(w => w.SourceAt == latest);
        Assert.Equal((74.52m, 11.9m, 59.48m), (first.WeightKg, first.FatMassKg, first.MuscleMassKg));
        // The wall clock of the scale, at +01:00.
        var local = latest.ToOffset(TimeSpan.FromHours(1));
        Assert.Equal((DateOnly.FromDateTime(local.DateTime), new TimeOnly(local.Hour, local.Minute)), (first.MeasuredOn, first.MeasuredAt));
        var alone = weights.Single(w => w.WeightKg == 75.8m);
        Assert.Equal(((decimal?)null, (decimal?)null), (alone.FatMassKg, alone.MuscleMassKg));

        var body = (await Page(browser, "/profile")).QuerySelector("section[aria-labelledby=h-body]")!;
        Assert.Equal(
            [("/profile/height", "Taille", "À renseigner"), ("/profile/weight", "Poids", $"74,52 kg · {Short(first.MeasuredOn)} · Withings"), ("/profile/composition", "Composition", "Masse grasse 11,9 kg · masse musculaire 59,48 kg")],
            Rows(body));

        var history = await Page(browser, "/profile/weight");
        Assert.Equal(["74,52 kg", "61,35 kg", "75,8 kg"], Loads(history));
        var row = history.QuerySelector("li.record")!;
        Assert.Equal("Withings", row.QuerySelector(".tag")!.TextContent);
        Assert.Equal(local.ToString("HH:mm", CultureInfo.InvariantCulture), row.QuerySelector(".record-note .num")!.TextContent);
        var delete = row.QuerySelector("a.text-link")!;
        Assert.Equal(($"/profile/weight/{first.Id}/delete", "Supprimer"), (delete.GetAttribute("href"), delete.TextContent.Trim()));
        Assert.Equal($"Supprimer la pesée Withings du {Short(first.MeasuredOn)} à {local:HH:mm}, 74,52 kg", delete.GetAttribute("aria-label"));
        Assert.StartsWith("Une pesée Withings se corrige chez Withings", history.QuerySelector("main p.muted.small")!.TextContent, StringComparison.Ordinal);
        // A received weigh-in is corrected at Withings, not here.
        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get($"/profile/weight/{first.Id}/edit")).StatusCode);
    }

    [Fact]
    public async Task A_scale_without_composition_gives_the_weight_alone_and_no_Composition_row()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.WeighIn(user, Instant(1, 7, 0), 74.5);

        await Sync();

        Assert.DoesNotContain(Rows((await Page(browser, "/profile")).QuerySelector("section[aria-labelledby=h-body]")!), r => r.Title == "Composition");
        Assert.Equal("/profile", (await browser.Get("/profile/composition")).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Every_page_is_read()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        for (var day = 1; day <= 5; day++)
        {
            _wearables.WeighIn(user, Instant(day, 7, 0), 70 + day, fat: 10, muscle: 50);
        }

        _wearables.PageSize = 4;

        await Sync();

        Assert.Equal(4, _wearables.Requests.Count);
        Assert.Contains(_wearables.Requests, r => r.PathAndQuery.Contains("&cursor=", StringComparison.Ordinal));
        var weights = await Weights();
        Assert.Equal(5, weights.Count);
        Assert.All(weights, w => Assert.Equal((10m, 50m), (w.FatMassKg, w.MuscleMassKg)));
    }

    [Fact]
    public async Task A_sync_done_again_adds_nothing_and_a_correction_at_Withings_is_taken()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var at = Instant(2, 7, 0);
        _wearables.WeighIn(user, at, 74.5, fat: 12, muscle: 59);
        _wearables.WeighIn(user, Instant(3, 7, 0), 74.8);
        await Sync();
        var before = await Weights();

        await Sync();
        Assert.Equal(before.Select(w => (w.Id, w.WeightKg, w.UpdatedAt)), (await Weights()).Select(w => (w.Id, w.WeightKg, w.UpdatedAt)));

        _wearables.Samples[user].RemoveAll(s => s.Timestamp == at);
        _wearables.WeighIn(user, at, 73.9, fat: 11.5, muscle: 59.2);
        await Sync();

        var corrected = (await Weights()).Single(w => w.SourceAt == at);
        Assert.Equal((before.Single(w => w.SourceAt == at).Id, 73.9m, 11.5m, 59.2m), (corrected.Id, corrected.WeightKg, corrected.FatMassKg, corrected.MuscleMassKg));
        Assert.Equal(2, (await Weights()).Count);
    }

    [Fact]
    public async Task What_I_typed_is_never_overwritten_and_one_typed_weight_a_day_ignores_the_received_ones()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var at = Instant(2, 7, 0);
        var day = DateOnly.FromDateTime(at.ToOffset(TimeSpan.FromHours(1)).DateTime);
        await Type(browser, "75,2", day);
        _wearables.WeighIn(user, at, 74.52);

        await Sync();
        await Type(browser, "75,4", day);
        await Sync();

        var weights = await Weights();
        Assert.Equal([(null, 75.4m), (BodyWeight.Withings, 74.52m)], weights.OrderBy(w => w.Source).Select(w => (w.Source, w.WeightKg)));
        // On a day, a typed weight has no time: it comes before the weigh-in, which is the latest.
        Assert.Equal(["74,52 kg", "75,4 kg"], Loads(await Page(browser, "/profile/weight")));
        // The form proposes the last typed weight, not the received one with its 2 decimals.
        Assert.Equal("75,4", (await Page(browser, "/profile/weight/new")).QuerySelector("input#weight")!.GetAttribute("value"));
    }

    [Fact]
    public async Task A_weight_typed_today_after_a_weigh_in_is_the_latest()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);
        // Typed now, after the weigh-in an hour before, whatever its day.
        var local = TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris);
        _wearables.WeighIn(user, _app.Time.GetUtcNow().AddHours(-1), 74.52, zoneOffset: Offset(local.Offset));
        await Sync();
        await Type(browser, "75", today);

        Assert.Equal(["75 kg", "74,52 kg"], Loads(await Page(browser, "/profile/weight")));
        Assert.StartsWith("75 kg ·", Rows((await Page(browser, "/profile")).QuerySelector("section[aria-labelledby=h-body]")!)[1].Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_received_weigh_in_deleted_here_never_comes_back_and_shows_nowhere()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var at = Instant(1, 18, 10);
        _wearables.WeighIn(user, at, 61.35, fat: 15.2, muscle: 43.81);
        _wearables.WeighIn(user, Instant(2, 7, 0), 74.8, fat: 12, muscle: 59);
        await Sync();
        var weighIn = (await Weights()).Single(w => w.SourceAt == at);
        var path = $"/profile/weight/{weighIn.Id}/delete";

        var question = await Page(browser, path);
        Assert.Equal("Supprimer cette pesée\u202f?", question.QuerySelector("h1")!.TextContent);
        var local = at.ToOffset(TimeSpan.FromHours(1));
        Assert.Equal(
            ["61,35 kg", "15,2 kg", "43,81 kg", $"{local.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("fr-FR"))} à {local:HH:mm}", "Withings"],
            question.QuerySelectorAll(".dl dd").Select(d => d.TextContent));
        Assert.Equal(["Poids", "Masse grasse", "Masse musculaire", "Date", "Source"], question.QuerySelectorAll(".dl dt").Select(d => d.TextContent));
        Assert.Equal("La suppression est définitive\u00a0: la pesée ne reviendra pas à la prochaine synchro. Elle n'est pas supprimée chez Withings.", question.QuerySelector(".alert-warn")!.TextContent.Trim());
        Assert.Equal("/profile/weight", question.QuerySelector(".back-title a")!.GetAttribute("href"));

        var done = await browser.Post(path, await browser.AntiforgeryToken(path));

        Assert.Equal("/profile/weight?deleted=true", done.Headers.Location!.OriginalString);
        var row = await Query(db => db.BodyWeights.IgnoreQueryFilters().AsNoTracking().SingleAsync(w => w.Id == weighIn.Id));
        Assert.Equal((at, (decimal?)null, (decimal?)null, (decimal?)null), (row.SourceAt!.Value, row.WeightKg, row.FatMassKg, row.MuscleMassKg));

        await Sync();

        Assert.Null((await Query(db => db.BodyWeights.IgnoreQueryFilters().AsNoTracking().SingleAsync(w => w.Id == weighIn.Id))).WeightKg);
        Assert.Equal(2, await Query(db => db.BodyWeights.IgnoreQueryFilters().CountAsync()));
        Assert.Equal(["74,8 kg"], Loads(await Page(browser, "/profile/weight")));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get(path)).StatusCode);
        Assert.DoesNotContain("61,35", (await Page(browser, "/profile")).Body!.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("43,81", (await Page(browser, "/profile/composition")).Body!.TextContent, StringComparison.Ordinal);

        // The last one: Profil, which then offers to type a weight.
        var last = (await Weights()).Single(w => w.WeightKg != null);
        var gone = await browser.Post($"/profile/weight/{last.Id}/delete", await browser.AntiforgeryToken($"/profile/weight/{last.Id}/delete"));
        Assert.Equal("/profile?weightDeleted=true", gone.Headers.Location!.OriginalString);
        Assert.Equal(("/profile/weight/new", "Poids", "À renseigner"), Rows((await Page(browser, "/profile")).QuerySelector("section[aria-labelledby=h-body]")!)[1]);
    }

    [Fact]
    public async Task A_weigh_in_deleted_at_Withings_stays_until_deleted_here()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.WeighIn(user, Instant(1, 7, 0), 74.5);
        await Sync();

        _wearables.Samples[user].Clear();
        await Sync();

        Assert.Equal([74.5m], (await Weights()).Select(w => w.WeightKg));
    }

    [Theory]
    [InlineData("500")]
    [InlineData("401")]
    [InlineData("404")]
    [InlineData("no-answer")]
    [InlineData("not-json")]
    public async Task One_athletes_failure_does_not_stop_the_others_and_the_next_pass_tries_again(string failure)
    {
        await _app.SignedInBrowser(StubUser.Member("athlete-a", "Athlete A"));
        await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        var (a, b) = (await Connected("athlete-a"), await Connected("athlete-b"));
        _wearables.WeighIn(a, Instant(1, 7, 0), 74.5);
        _wearables.WeighIn(b, Instant(1, 7, 0), 88.25);
        _wearables.Faults[$"GET /api/v1/users/{a}/timeseries"] = failure switch
        {
            "no-answer" => StubOpenWearables.Throw,
            "not-json" => () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>74.5</html>") },
            _ => () => StubOpenWearables.Json((HttpStatusCode)int.Parse(failure, CultureInfo.InvariantCulture), new { detail = "74.5" }),
        };

        await Sync();

        Assert.Equal([88.25m], await Query(db => db.BodyWeights.IgnoreQueryFilters().Select(w => w.WeightKg).ToListAsync()));
        Assert.Contains(_app.Logs.Lines, l => l.Contains("Open Wearables did not read the weigh-ins", StringComparison.Ordinal));

        _wearables.Faults.Clear();
        await Sync();
        Assert.Equal(2, await Query(db => db.BodyWeights.IgnoreQueryFilters().CountAsync()));
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains("74.5", StringComparison.Ordinal) || l.Contains("74,5", StringComparison.Ordinal) || l.Contains("88.25", StringComparison.Ordinal) || l.Contains("88,25", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Two_pods_reading_at_once_add_nothing_twice()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        for (var day = 1; day <= 30; day++)
        {
            _wearables.WeighIn(user, Instant(day, 7, 0), 70 + (day / 10.0), fat: 12, muscle: 58);
        }

        // Four, as a rolling update can have three pods and more.
        var sync = _app.Services.GetRequiredService<WithingsSync>();
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => sync.ReadAll(TestContext.Current.CancellationToken), TestContext.Current.CancellationToken)));

        Assert.Equal(30, await Query(db => db.BodyWeights.IgnoreQueryFilters().CountAsync()));
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains("Withings sync failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Only_connected_athletes_are_read_and_a_disconnection_stops_the_reading()
    {
        await _app.SignedInBrowser(StubUser.Member());
        await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        var user = await Connected("athlete-a");
        _wearables.WeighIn(user, Instant(1, 7, 0), 74.5);
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set withings_connected_at = null"));

        await Sync();

        Assert.Empty(_wearables.Requests);
        Assert.Equal(0, await Query(db => db.BodyWeights.IgnoreQueryFilters().CountAsync()));
    }

    [Fact]
    public async Task A_lost_access_is_still_read_and_what_was_received_stays()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.Connections[user] = ("revoked", null);
        _wearables.WeighIn(user, Instant(1, 7, 0), 74.5);

        await Sync();

        Assert.Single(await Weights());
        var profile = await Page(browser, "/profile");
        Assert.Equal("Connexion perdue", profile.QuerySelector("section[aria-labelledby=h-connections] .tag")!.TextContent.Trim());
        Assert.Contains("74,5 kg", profile.QuerySelector("section[aria-labelledby=h-body]")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Values_out_of_bounds_are_skipped_and_counted_without_the_value()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.WeighIn(user, Instant(1, 7, 0), 1234.5);
        _wearables.WeighIn(user, Instant(2, 7, 0), 74.5, fat: -3);
        _wearables.WeighIn(user, Instant(3, 7, 0), 74.567, fat: 12.345, muscle: 58.004);
        // Fat and muscle without a weight: not a weigh-in.
        _wearables.Samples[user].Add(new(Instant(4, 7, 0), "+01:00", "body_fat_mass", 12));

        await Sync();

        var kept = Assert.Single(await Weights());
        Assert.Equal((74.57m, 12.35m, 58m), (kept.WeightKg, kept.FatMassKg, kept.MuscleMassKg));
        Assert.Contains(_app.Logs.Lines, l => l.Contains("1 weigh-ins added, 0 corrected, 2 out of range", StringComparison.Ordinal));
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains("1234.5", StringComparison.Ordinal) || l.Contains("1234,5", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_composition_page_shows_the_latest_weigh_in_and_the_trend_of_90_days()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var latest = Instant(1, 6, 42);
        _wearables.WeighIn(user, latest, 74.52, fat: 11.9, muscle: 59.48);
        // A later weigh-in without composition: the page keeps the latest one that has it.
        _wearables.WeighIn(user, Instant(0, 0, 0).AddMinutes(-30), 74.4);
        _wearables.WeighIn(user, Instant(30, 7, 0), 75, fat: 12.6, muscle: 59.1);
        _wearables.WeighIn(user, Instant(80, 7, 0), 75.5, fat: 13.1, muscle: 58.9);
        _wearables.WeighIn(user, Instant(95, 7, 0), 76, fat: 14, muscle: 58);
        await Sync();

        var page = await Page(browser, "/profile/composition");

        Assert.Equal("Composition", page.QuerySelector("h1")!.TextContent);
        Assert.Equal("/profile", page.QuerySelector(".back-title a")!.GetAttribute("href"));
        Assert.StartsWith("Ces valeurs sont des estimations de ta balance", page.QuerySelector("main p")!.TextContent, StringComparison.Ordinal);
        var local = latest.ToOffset(TimeSpan.FromHours(1));
        Assert.Equal(
            [$"{local.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("fr-FR"))} à {local:HH:mm}", "74,52 kg", "11,9 kg · 16 % du poids", "59,48 kg"],
            page.QuerySelectorAll("#h-last + .dl dd").Select(d => d.TextContent));
        var charts = page.QuerySelectorAll("svg.load-chart");
        Assert.Equal(["Masse grasse, en kg", "Masse musculaire, en kg"], page.QuerySelectorAll("h3").Select(h => h.TextContent));
        Assert.Equal(2, charts.Length);
        Assert.StartsWith("Masse grasse du ", charts[0].GetAttribute("aria-label"), StringComparison.Ordinal);
        Assert.EndsWith(": de 13,1 à 11,9 kg.", charts[0].GetAttribute("aria-label"), StringComparison.Ordinal);
        Assert.Equal(3, charts[0].QuerySelector("polyline")!.GetAttribute("points")!.Split(' ').Length);
        Assert.Single(charts[0].QuerySelectorAll("circle"));
        // Both charts cover the same kilos: four grid lines a kilo apart.
        Assert.Equal(["11", "12", "13", "14"], charts[0].QuerySelectorAll("text[text-anchor=end]").Select(t => t.TextContent).Order());
        Assert.Equal(4, charts[1].QuerySelectorAll("line.lc-grid").Length);
        Assert.Equal("Toutes les valeurs", page.QuerySelector("details summary")!.TextContent);
        Assert.Equal(
            [["11,9 kg", "59,48 kg"], ["12,6 kg", "59,1 kg"], ["13,1 kg", "58,9 kg"]],
            page.QuerySelectorAll("details tbody tr").Select(r => r.QuerySelectorAll("td").Skip(1).Select(c => c.TextContent).ToArray()));
    }

    [Fact]
    public async Task With_a_single_weigh_in_in_90_days_the_composition_page_shows_it_alone()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.WeighIn(user, Instant(95, 7, 0), 75, fat: 12.6, muscle: 59.1);
        await Sync();

        var page = await Page(browser, "/profile/composition");

        Assert.Equal("Dernière pesée", page.QuerySelector("#h-last")!.TextContent);
        Assert.Empty(page.QuerySelectorAll("svg.load-chart"));
        Assert.Null(page.QuerySelector("details"));
    }

    [Fact]
    public async Task No_other_athlete_can_read_or_delete_my_received_weigh_ins()
    {
        Guid user = default;
        await _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            user = await Connected("isolation-athlete-a");
            _wearables.WeighIn(user, Instant(1, 7, 0), 74.52, fat: 11.9, muscle: 59.48);
            await Sync();
            var delete = (await Page(athleteA, "/profile/weight")).QuerySelector("li.record a")!.GetAttribute("href")!;
            return new IsolationCase(
                [(HttpMethod.Get, delete), (HttpMethod.Post, delete), (HttpMethod.Get, delete.Replace("/delete", "/edit", StringComparison.Ordinal))],
                async owner => Assert.Equal(["74,52 kg"], Loads(await Page(owner, "/profile/weight"))));
        });

        var b = await _app.SignedInBrowser(StubUser.Member("isolation-athlete-b", "Athlete B"));
        Assert.Equal("/profile", (await b.Get("/profile/composition")).Headers.Location!.OriginalString);
        Assert.Equal("/profile/weight/new", (await b.Get("/profile/weight")).Headers.Location!.OriginalString);
        Assert.DoesNotContain("59,48", (await Page(b, "/profile")).Body!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_reset_deletes_the_received_weigh_ins_and_those_deleted()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.WeighIn(user, Instant(1, 7, 0), 74.52, fat: 11.9, muscle: 59.48);
        _wearables.WeighIn(user, Instant(2, 7, 0), 74.8);
        await Sync();
        var deleted = (await Weights()).Single(w => w.WeightKg == 74.8m);
        await browser.Post($"/profile/weight/{deleted.Id}/delete", await browser.AntiforgeryToken($"/profile/weight/{deleted.Id}/delete"));

        var reset = await browser.Post("/profile/reset", await browser.AntiforgeryToken("/profile/reset"), ("Word", "EFFACER"));

        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Equal(0, await Query(db => db.BodyWeights.IgnoreQueryFilters().CountAsync()));
    }

    [Fact]
    public async Task The_onboarding_step_shows_and_changes_typed_weights_only()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        _wearables.WeighIn(user, _app.Time.GetUtcNow().AddMinutes(-5), 74.52);
        await Sync();

        var step = await Page(browser, "/start/profile");
        Assert.Equal("Poids (facultatif)Ajouter", step.QuerySelectorAll("main details summary")[1].TextContent.Trim());

        await browser.Post("/start/profile", await browser.AntiforgeryToken("/start/profile"), ("Sex", "men"), ("Height", ""), ("Weight", "75"));

        Assert.Equal([(null, 75m), (BodyWeight.Withings, 74.52m)], (await Weights()).OrderBy(w => w.Source).Select(w => (w.Source, w.WeightKg)));
    }

    [Fact]
    public async Task The_whole_history_is_asked_once_and_read_once_when_Open_Wearables_has_fetched_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a", history: false);
        _wearables.WeighIn(user, Instant(2, 7, 0), 74.5);
        _wearables.WeighIn(user, Instant(400, 7, 0), 80.1, fat: 14, muscle: 60);
        _wearables.WeighIn(user, Instant(2000, 7, 0), 82.4);

        // First pass: the usual 100 days, then the ask, of every day Open Wearables can fetch.
        await Sync();
        Assert.Equal(["GET", "POST"], _wearables.Requests.Select(r => r.Method.Method));
        var ask = _wearables.Requests.Last();
        Assert.Equal($"/api/v1/providers/withings/users/{user}/sync/historical?days=3650", ask.PathAndQuery);
        Assert.Equal(StubOpenWearables.Key, ask.Key);
        Assert.Equal([74.5m], (await Weights()).Select(w => w.WeightKg));
        var asked = (await History()).AskedAt!.Value;
        Assert.Equal(_app.Time.GetUtcNow(), asked, TimeSpan.FromSeconds(1));
        Assert.Contains(_app.Logs.Lines, l => l.Contains("Withings history asked for athlete", StringComparison.Ordinal));

        // Nothing recorded yet, then a fetch running: it waits, and does not ask again.
        await Sync();
        _wearables.History(user, "in_progress", asked.AddSeconds(5));
        await Sync();
        Assert.DoesNotContain(_wearables.Requests, r => r.Method == HttpMethod.Post);
        var look = _wearables.Requests.Last();
        Assert.StartsWith($"/api/v1/users/{user}/sync/history?scope=historical&provider=withings&since=", look.PathAndQuery, StringComparison.Ordinal);
        Assert.Single(await Weights());

        // Done: the whole range is read once, by the usual rules.
        _wearables.HistoryRuns[user].Clear();
        _wearables.History(user, "success", asked.AddSeconds(5));
        await Sync();
        var whole = _wearables.Requests.Last(r => r.PathAndQuery.Contains("/timeseries?", StringComparison.Ordinal));
        var query = System.Web.HttpUtility.ParseQueryString(new Uri(StubOpenWearables.BaseUrl + whole.PathAndQuery).Query);
        Assert.Equal(asked.AddDays(-3650), DateTimeOffset.Parse(query["start_time"]!, CultureInfo.InvariantCulture), TimeSpan.FromSeconds(1));
        Assert.Equal([74.5m, 80.1m, 82.4m], (await Weights()).Select(w => w.WeightKg));
        Assert.Equal((14m, 60m), ((await Weights())[1].FatMassKg!.Value, (await Weights())[1].MuscleMassKg!.Value));
        Assert.NotNull((await History()).ReadAt);
        Assert.Equal(["74,5 kg", "80,1 kg", "82,4 kg"], Loads(await Page(browser, "/profile/weight")));

        // Never again: the next passes read the usual 100 days only.
        await Sync();
        Assert.Equal(["GET"], _wearables.Requests.Select(r => r.Method.Method));
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains("80.1", StringComparison.Ordinal) || l.Contains("80,1", StringComparison.Ordinal) || l.Contains("82.4", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_old_weigh_in_deleted_here_or_a_typed_weight_is_left_alone_by_the_history()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a");
        var old = Instant(300, 7, 0);
        _wearables.WeighIn(user, old, 80.1);
        var typedDay = DateOnly.FromDateTime(Instant(500, 7, 0).ToOffset(TimeSpan.FromHours(1)).DateTime);
        await Type(browser, "81", typedDay);

        // A first history brought the weigh-in of 300 days ago; the athlete deleted it.
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set withings_history_asked_at = null, withings_history_read_at = null"));
        await Sync();
        _wearables.History(user, "success", _app.Time.GetUtcNow());
        await Sync();
        var weighIn = (await Weights()).Single(w => w.SourceAt == old);
        await browser.Post($"/profile/weight/{weighIn.Id}/delete", await browser.AntiforgeryToken($"/profile/weight/{weighIn.Id}/delete"));

        // A new connection brings the history in again.
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set withings_history_asked_at = null, withings_history_read_at = null"));
        await Sync();
        await Sync();

        Assert.Null((await Weights()).Single(w => w.SourceAt == old).WeightKg);
        Assert.Equal([(null, 81m), (BodyWeight.Withings, (decimal?)null)], (await Weights()).OrderBy(w => w.Source).Select(w => (w.Source, w.WeightKg)));
    }

    [Theory]
    [InlineData("no-answer")]
    [InlineData("failed")]
    [InlineData("stale")]
    [InlineData("nothing-for-a-day")]
    public async Task A_history_Open_Wearables_could_not_fetch_is_asked_again(string failure)
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a", history: false);
        _wearables.WeighIn(user, Instant(400, 7, 0), 80.1);
        if (failure == "no-answer")
        {
            _wearables.Faults[$"POST /api/v1/providers/withings/users/{user}/sync/historical"] = StubOpenWearables.Throw;
        }

        await Sync();
        switch (failure)
        {
            case "no-answer":
                Assert.Null((await History()).AskedAt);
                Assert.Contains(_app.Logs.Lines, l => l.Contains("Open Wearables did not ask for the Withings history", StringComparison.Ordinal));
                _wearables.Faults.Clear();
                break;
            case "nothing-for-a-day":
                _app.Time.Advance(WithingsSync.HistoryPatience + TimeSpan.FromMinutes(1));
                await Sync();
                Assert.Null((await History()).AskedAt);
                break;
            default:
                _wearables.History(user, failure, _app.Time.GetUtcNow());
                await Sync();
                Assert.Null((await History()).AskedAt);
                Assert.Contains(_app.Logs.Lines, l => l.Contains("Withings history not fetched for athlete", StringComparison.Ordinal));
                break;
        }

        // The next pass asks again, and the usual reading went on all along.
        await Sync();
        Assert.Contains(_wearables.Requests, r => r.Method == HttpMethod.Post);
        Assert.NotNull((await History()).AskedAt);
        Assert.Null((await History()).ReadAt);
    }

    [Fact]
    public async Task Two_pods_ask_for_the_history_once()
    {
        await _app.SignedInBrowser(StubUser.Member());
        var user = await Connected("athlete-a", history: false);
        _wearables.Clear();

        var sync = _app.Services.GetRequiredService<WithingsSync>();
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => sync.ReadAll(TestContext.Current.CancellationToken), TestContext.Current.CancellationToken)));

        Assert.Single(_wearables.Requests, r => r.Method == HttpMethod.Post);
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains("Withings sync failed", StringComparison.Ordinal));
    }

    private async Task<(DateTimeOffset? AskedAt, DateTimeOffset? ReadAt)> History(string subject = "athlete-a")
    {
        var athlete = await Query(db => db.Athletes.AsNoTracking().SingleAsync(a => a.Subject == subject));
        return (athlete.WithingsHistoryAskedAt, athlete.WithingsHistoryReadAt);
    }

    /// <summary>A UTC instant <paramref name="daysAgo"/> days before now, at that time of day, to the second.</summary>
    private DateTimeOffset Instant(int daysAgo, int hour, int minute)
    {
        var day = _app.Time.GetUtcNow().UtcDateTime.Date.AddDays(-daysAgo);
        var at = new DateTimeOffset(day.AddHours(hour).AddMinutes(minute), TimeSpan.Zero);
        return at > _app.Time.GetUtcNow() ? at.AddDays(-1) : at;
    }

    private static string Offset(TimeSpan offset) => (offset < TimeSpan.Zero ? "-" : "+") + offset.ToString(@"hh\:mm", CultureInfo.InvariantCulture);

    private static string Short(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.GetCultureInfo("fr-FR"));

    private async Task Sync()
    {
        _wearables.Clear();
        await _app.Services.GetRequiredService<WithingsSync>().ReadAll(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Connects the athlete as #832 does: a user in Open Wearables, and the connection Chalker remembers. Unless
    /// <paramref name="history"/> is false, the history is already read (#889), so that only the usual reading is done.
    /// </summary>
    private async Task<Guid> Connected(string subject, bool history = true)
    {
        var user = Guid.NewGuid();
        var now = _app.Time.GetUtcNow();
        DateTimeOffset? read = history ? now : null;
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set wearables_user_id = {user}, withings_connected_at = {now}, withings_history_asked_at = {read}, withings_history_read_at = {read} where subject = {subject}"));
        _wearables.Connections[user] = ("active", now);
        return user;
    }

    private static async Task Type(HttpClient browser, string weight, DateOnly day)
    {
        var saved = await browser.Post("/profile/weight/new", await browser.AntiforgeryToken("/profile/weight/new"), ("Weight", weight), ("Date", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
    }

    private Task<List<BodyWeight>> Weights() => Query(db => db.BodyWeights.IgnoreQueryFilters().AsNoTracking().OrderByDescending(w => w.SourceAt).ToListAsync());

    private async Task<T> Query<T>(Func<ChalkerDbContext, Task<T>> query)
    {
        using var scope = _app.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }

    private async Task Execute(Func<ChalkerDbContext, Task<int>> command) => await Query(command);

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private static IEnumerable<string> Loads(IHtmlDocument page) => page.QuerySelectorAll("li.record .record-load").Select(l => l.TextContent);

    private static List<(string Link, string Title, string Value)> Rows(AngleSharp.Dom.IElement section) =>
        [.. section.QuerySelectorAll("a.row").Select(a => (a.GetAttribute("href")!, a.QuerySelector(".row-title")!.TextContent, a.QuerySelector(".muted")!.TextContent))];
}
