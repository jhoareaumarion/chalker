using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #904, ADR 0061 section 3: Polar's settings in Profil. The athlete's heart rate sensor applies to every Polar workout, past
// ones included, and wins over the inference. The page is the same for every watch (#948): GarminConnectionTests covers Garmin's.
public class PolarSettingsTests(PostgresServer postgres) : IAsyncLifetime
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
    public async Task The_page_offers_the_choices_and_saves_one_that_is_shown_again()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("athlete-a"));
        var user = await Connected("athlete-a", new DateTimeOffset(2026, 12, 21, 17, 59, 0, TimeSpan.Zero));

        var page = await Page(browser, "/profile/polar");

        Assert.Equal("Polar", page.QuerySelector("h1")!.TextContent);
        Assert.Contains("Connecté · dernière synchro le 21 déc. 2026 à 18:59", page.QuerySelector(".card .muted")!.TextContent.Trim(), StringComparison.Ordinal);
        // The same choices for every watch (ADR 0062 section 6).
        Assert.Equal(["Automatique", "Ceinture cardio", "Poignet"], page.QuerySelectorAll("fieldset .check > span").Select(l => l.FirstChild!.TextContent));
        Assert.Equal(["auto"], page.QuerySelectorAll("input[name=Sensor]:checked").Select(i => i.GetAttribute("value")));
        Assert.Equal("/profile/polar/disconnect", page.QuerySelector("section a.btn-danger")!.GetAttribute("href"));
        Assert.Null(page.QuerySelector(".alert-success"));

        var saved = await Choose(browser, "wrist");

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var after = await Page(browser, saved.Headers.Location!.OriginalString);
        Assert.Equal("Capteur cardio enregistré.", after.QuerySelector(".alert-success[role=status]")!.TextContent);
        Assert.Equal(["wrist"], after.QuerySelectorAll("input[name=Sensor]:checked").Select(i => i.GetAttribute("value")));
        Assert.Equal("wrist", await Sensor("athlete-a"));

        await Choose(browser, "auto");
        Assert.Null(await Sensor("athlete-a"));
        Assert.Equal(HttpStatusCode.BadRequest, (await Choose(browser, "elbow")).StatusCode);
        Assert.NotEqual(Guid.Empty, user);
    }

    [Fact]
    public async Task The_choice_applies_to_a_workout_already_linked_and_wins_over_the_inference()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("athlete-a"));
        var user = await Connected("athlete-a", _app.Time.GetUtcNow());
        var athlete = await AthleteId("athlete-a");
        _wearables.PolarExercise(user, "Strap1", Ago(1, 18, 5), strap: true);
        _wearables.PolarExercise(user, "NoStrap", Ago(2, 18, 5), strap: false);
        await Pass();
        var withStrap = await Saved(athlete, 1);
        var without = await Saved(athlete, 2);
        await Execute(db => db.Database.ExecuteSqlAsync($"update workouts set session_id = {withStrap} where source_id = 'Strap1'"));
        await Execute(db => db.Database.ExecuteSqlAsync($"update workouts set session_id = {without} where source_id = 'NoStrap'"));

        // No choice: the strap's RR intervals say chest, the other is unknown.
        Assert.Equal("Polar · ceinture cardio", (await Line(browser, withStrap))[..23]);
        Assert.StartsWith("Polar · 18:05", await Line(browser, without), StringComparison.Ordinal);
        Assert.Null((await Watch(browser, without)).QuerySelector(".alert-warn"));

        await Choose(browser, "wrist");
        Assert.StartsWith("Polar · poignet", await Line(browser, withStrap), StringComparison.Ordinal);
        Assert.NotNull((await Watch(browser, withStrap)).QuerySelector(".alert-warn"));
        Assert.StartsWith("Polar · poignet", await Line(browser, without), StringComparison.Ordinal);

        await Choose(browser, "chest");
        Assert.StartsWith("Polar · ceinture cardio", await Line(browser, without), StringComparison.Ordinal);
        Assert.Null((await Watch(browser, without)).QuerySelector(".alert-warn"));

        await Choose(browser, "auto");
        Assert.StartsWith("Polar · 18:05", await Line(browser, without), StringComparison.Ordinal);
    }

    [Fact]
    public async Task One_athletes_choice_changes_nothing_for_another()
    {
        var browserA = await _app.SignedInBrowser(StubUser.Member("isolation-athlete-a", "Athlete A"));
        var browserB = await _app.SignedInBrowser(StubUser.Member("isolation-athlete-b", "Athlete B"));
        var a = await Connected("isolation-athlete-a", _app.Time.GetUtcNow());
        await Connected("isolation-athlete-b", _app.Time.GetUtcNow());
        var athleteA = await AthleteId("isolation-athlete-a");
        _wearables.PolarExercise(a, "Strap1", Ago(1, 18, 5), strap: true);
        await Pass();
        var session = await Saved(athleteA, 1);
        await Execute(db => db.Database.ExecuteSqlAsync($"update workouts set session_id = {session} where source_id = 'Strap1'"));

        await Choose(browserB, "wrist");

        Assert.Equal("wrist", await Sensor("isolation-athlete-b"));
        Assert.Null(await Sensor("isolation-athlete-a"));
        Assert.StartsWith("Polar · ceinture cardio", await Line(browserA, session), StringComparison.Ordinal);
        Assert.Equal(["auto"], (await Page(browserA, "/profile/polar")).QuerySelectorAll("input[name=Sensor]:checked").Select(i => i.GetAttribute("value")));
    }

    [Fact]
    public async Task Without_Polar_connected_the_page_goes_back_to_Profil_and_a_choice_is_refused()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("athlete-a"));

        Assert.Equal("/profile", (await browser.Get("/profile/polar")).Headers.Location!.OriginalString);
        Assert.Equal("/profile", (await Choose(browser, "wrist")).Headers.Location!.OriginalString);
        Assert.Null(await Sensor("athlete-a"));
    }

    [Fact]
    public async Task The_rows_of_Profil_say_the_last_sync_in_a_few_words_and_Polar_opens_its_settings()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("athlete-a"));
        var user = await Connected("athlete-a", null);
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set withings_connected_at = {_app.Time.GetUtcNow()}"));
        var withings = _wearables.Connections;

        async Task<(string Withings, string Polar)> Lines(DateTimeOffset? polar, DateTimeOffset? other)
        {
            _wearables.PolarConnections[user] = ("active", polar);
            _wearables.Connections[user] = ("active", other);
            var items = (await Page(browser, "/profile")).QuerySelectorAll("section[aria-labelledby=h-connections] li");
            return (items[0].QuerySelector(".muted")!.TextContent.Trim(), items[1].QuerySelector(".muted")!.TextContent.Trim());
        }

        var now = _app.Time.GetUtcNow();
        var local = TimeZoneInfo.ConvertTime(now, Zone);
        Assert.Equal(("Synchro à venir", "Synchro à venir"), await Lines(null, null));
        Assert.Equal(($"Synchro à {local:HH:mm}", "Synchro hier"), await Lines(now.AddDays(-1), now));
        var older = TimeZoneInfo.ConvertTime(now.AddDays(-5), Zone);
        Assert.Equal(("Synchro hier", $"Synchro {older.ToString("d MMM", System.Globalization.CultureInfo.CurrentCulture)}"), await Lines(older, now.AddDays(-1)));

        var polarRow = (await Page(browser, "/profile")).QuerySelector("section[aria-labelledby=h-connections] li.row-split")!;
        Assert.Equal("/profile/polar", polarRow.QuerySelector("a.row")!.GetAttribute("href"));
        Assert.Equal("Déconnecter Polar", polarRow.QuerySelector(":scope > a.btn-danger")!.GetAttribute("aria-label"));
    }

    private async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.True(response.StatusCode == HttpStatusCode.OK, string.Join("\n", _app.Logs.Lines.Where(l => l.Contains("xception", StringComparison.Ordinal))));
        return await response.ReadHtml();
    }

    private static async Task<HttpResponseMessage> Choose(HttpClient browser, string sensor) =>
        await browser.Post("/profile/polar", await browser.AntiforgeryToken("/profile/target"), ("Sensor", sensor));

    private async Task<AngleSharp.Dom.IElement> Watch(HttpClient browser, Guid session) => (await Page(browser, $"/sessions/{session}")).QuerySelector("#effort .effort-watch")!;

    private async Task<string> Line(HttpClient browser, Guid session) => (await Watch(browser, session)).QuerySelector("p.muted")!.TextContent;

    private TimeZoneInfo Zone => _app.Services.GetRequiredService<ChalkerSettings>().TimeZone;

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Zone).DateTime);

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
    private async Task<Guid> Connected(string subject, DateTimeOffset? lastSync)
    {
        var user = Guid.NewGuid();
        var now = _app.Time.GetUtcNow();
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set wearables_user_id = {user}, polar_connected_at = {now} where subject = {subject}"));
        _wearables.PolarConnections[user] = ("active", lastSync);
        return user;
    }

    private Task<Guid> AthleteId(string subject) => Query(db => db.Athletes.Where(x => x.Subject == subject).Select(x => x.Id).SingleAsync());

    private Task<string?> Sensor(string subject) => Query(db => db.Athletes.Where(x => x.Subject == subject).Select(x => x.PolarSensor).SingleAsync());

    private async Task<Guid> Saved(Guid athlete, int daysAgo)
    {
        using var scope = _app.Services.CreateScope();
        await using var db = new ChalkerDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
        var performed = Today().AddDays(-daysAgo).ToDateTime(new TimeOnly(18, 0));
        var (input, errors) = SessionInput.Validate(performed, null, [new PartFields(PartType.FreeForm, "Hyrox sim")], performed.AddHours(2));
        Assert.Empty(errors);
        var session = Session.Create(input!, _app.Time.GetUtcNow());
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
