using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #909, ADR 0061 section 5: the card « Avant ta séance » on the start of a run of today, from the athlete's nights, and
// the adjustment it applies before the run, saved only when the run is validated.
public sealed class RunPrepTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    // The baseline alternates ±0.1 around ln 60 ms: its SD is this.
    private static readonly double Sd = Math.Sqrt(28 * 0.01 / 27);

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

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    private DateOnly Today => DateOnly.FromDateTime(LocalNow);

    [Fact]
    public async Task Before_three_weeks_of_nights_or_within_the_band_there_is_no_card_and_Commencer_as_today()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);

        await Nights(athlete, i => i < 7 ? 40 : Baseline(i), count: 20);
        AssertNoCard(await (await browser.Get(run)).ReadHtml());

        await Execute(db => db.Nights.IgnoreQueryFilters().ExecuteDeleteAsync());
        await Nights(athlete, i => i < 7 ? 60 : Baseline(i));
        AssertNoCard(await (await browser.Get(run)).ReadHtml());
    }

    [Fact]
    public async Task Below_the_band_the_card_shows_the_gauge_and_offers_to_lighten_the_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);
        await Nights(athlete, i => i < 7 ? Below(0.75) : Baseline(i));

        var page = await (await browser.Get(run)).ReadHtml();

        var card = Card(page)!;
        var gauge = Assert.Single(card.QuerySelectorAll("svg[role=img]"));
        Assert.Equal("VFC de nuit, moyenne des 7 nuits\u202f: 56 ms, \u22127\u202f%, sous tes valeurs habituelles, de 57 à 63 ms.", gauge.GetAttribute("aria-label"));
        Assert.Equal("Suggestion : allège la séance d’environ 25\u202f%.", card.QuerySelector(".prep-line")!.TextContent);
        var lighten = page.QuerySelector("#run-start .actionbar a.btn-primary[data-prep]")!;
        Assert.Equal(("Alléger la séance", $"{run}?adjust=lighten"), (lighten.TextContent, lighten.GetAttribute("href")));
        var begin = page.QuerySelector("#run-begin")!;
        Assert.Equal("Commencer quand même", begin.TextContent);
        Assert.False(begin.ClassList.Contains("btn-primary"));
        Assert.Equal("Commencer quand même", page.QuerySelector("#run")!.GetAttribute("data-l-begin"));
        Assert.Empty(LoggedValues.Stating(_app.Logs.Lines, "56", "57", "63"));
    }

    [Theory]
    [InlineData(1.5, 7.5, "Passer en récup active", "recover", 1)]
    [InlineData(0, 5, "Alléger le WOD", "wod", 2)]
    [InlineData(0.75, 5, "Alléger la séance", "lighten", 2)]
    public async Task Well_below_offers_active_recovery_and_a_short_night_alone_the_WOD(double below, double lastHours, string button, string code, int gauges)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);
        await Nights(athlete, i => i < 7 ? Below(below) : Baseline(i), lastHours);

        var page = await (await browser.Get(run)).ReadHtml();

        var lighten = page.QuerySelector("#run-start .actionbar a[data-prep]")!;
        Assert.Equal((button, $"{run}?adjust={code}"), (lighten.TextContent, lighten.GetAttribute("href")));
        var labels = Card(page)!.QuerySelectorAll("svg[role=img]").Select(svg => svg.GetAttribute("aria-label")!).ToList();
        Assert.Equal(gauges, labels.Count);
        if (gauges == 2)
        {
            // A short night alone reads first; with the RMSSD below its band, the RMSSD does.
            Assert.Equal("Dernière nuit\u202f: 5 h 00, pour 7 h 30 d’habitude.", labels[code == "wod" ? 0 : 1]);
        }
    }

    [Fact]
    public async Task Lightening_shows_the_plan_lightened_and_saves_nothing_before_the_run_is_validated()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);
        await Nights(athlete, i => i < 7 ? Below(0.75) : Baseline(i));

        var page = await (await browser.Get($"{run}?adjust=lighten")).ReadHtml();

        var card = Card(page)!;
        Assert.Equal("Séance allégée d’environ 25\u202f%.", card.QuerySelector(".prep-line")!.TextContent);
        Assert.Equal(run, card.QuerySelector("[data-prep] a")!.GetAttribute("href"));
        Assert.Empty(card.QuerySelectorAll("svg[role=img]"));
        Assert.Null(page.QuerySelector("#run-start .actionbar a"));
        Assert.Equal("Commencer", page.QuerySelector("#run-begin")!.TextContent);
        var changes = page.QuerySelectorAll("template[data-changes]").Select(t => string.Join(' ', ((IHtmlTemplateElement)t).Content.TextContent.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))).ToList();
        Assert.Equal(["Back squat 100 devient → 75 kg", "KB Row 24 devient → 20 kg"], changes);
        Assert.Equal(["75", "75", "75", "20"], page.QuerySelectorAll("[data-step]:not([data-kind=rest])").Select(s => s.GetAttribute("data-load")));
        Assert.Equal("lighten", page.QuerySelector("#run-finish input[name=adjust]")!.GetAttribute("value"));
        Assert.EndsWith(":lighten", page.QuerySelector("#run")!.GetAttribute("data-key"), StringComparison.Ordinal);

        var plan = await Saved(athlete);
        Assert.True(plan.IsPlanned);
        Assert.Equal(100m, plan.Parts.OfType<StrengthPart>().Single().Sets.Max(s => s.LoadKg));
    }

    [Fact]
    public async Task A_run_validated_after_lightening_is_saved_as_the_plan_lightened()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);
        var page = await (await browser.Get($"{run}?adjust=lighten")).ReadHtml();
        var version = page.QuerySelector("input[name=version]")!.GetAttribute("value")!;
        var started = _app.Time.GetUtcNow().ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);

        var saved = await browser.Post(run, await browser.AntiforgeryToken(run), ("version", version), ("startedAt", started), ("adjust", "lighten"),
            ("results[0].Step", "0"), ("results[0].Reps", "3"), ("results[0].Load", "75"),
            ("results[1].Step", "1"), ("results[1].Reps", "3"), ("results[1].Load", "75"),
            ("results[2].Step", "2"), ("results[2].Reps", "3"), ("results[2].Load", "75"),
            ("results[3].Step", "3"), ("results[3].Reps", "10"), ("results[3].Load", "16"));

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var done = await Saved(athlete);
        Assert.False(done.IsPlanned);
        Assert.Equal([75m, 75m, 75m], done.Parts.OfType<StrengthPart>().Single().Sets.Select(s => s.LoadKg));
        Assert.Equal(16m, done.Parts.OfType<AccessoryPart>().Single().Movements.Single().Quantities.Single().Value);
    }

    [Fact]
    public async Task An_active_recovery_replaces_the_parts_and_is_saved_so()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);

        var page = await (await browser.Get($"{run}?adjust=recover")).ReadHtml();

        Assert.Equal("Séance remplacée par une récup active.", Card(page)!.QuerySelector(".prep-line")!.TextContent);
        Assert.Equal(["Force A", "Renfo B"], page.QuerySelectorAll("#run-start .prep-off h3").Select(h => h.TextContent));
        Assert.Equal(["Récup active · 20\u00a0min"], page.QuerySelectorAll("li[data-part]").Select(p => p.GetAttribute("data-title")));
        Assert.Equal("free", page.QuerySelector("[data-step]")!.GetAttribute("data-kind"));

        var saved = await browser.Post(run, await browser.AntiforgeryToken(run), ("version", page.QuerySelector("input[name=version]")!.GetAttribute("value")!),
            ("adjust", "recover"), ("results[0].Step", "0"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var done = await Saved(athlete);
        var part = Assert.IsType<FreeFormPart>(Assert.Single(done.Parts));
        Assert.StartsWith("Récup active d’environ 20 min", part.Description, StringComparison.Ordinal);
        Assert.False(done.IsPlanned);
    }

    [Fact]
    public async Task Only_a_plan_of_today_shows_the_card()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var yesterday = await Plan(athlete, LocalNow.AddDays(-1));
        await Nights(athlete, i => i < 7 ? Below(0.75) : Baseline(i));

        AssertNoCard(await (await browser.Get(yesterday)).ReadHtml());
    }

    // ADR 0005: the nights are the athlete's; another athlete's plan of today shows nothing of them.
    [Fact]
    public async Task The_card_reads_only_my_own_nights()
    {
        var a = await _app.SignedInBrowser(StubUser.Member("isolation-athlete-a", "Athlete A"));
        var b = await _app.SignedInBrowser(StubUser.Member("isolation-athlete-b", "Athlete B"));
        var athleteA = await AthleteOf(a);
        var runA = await Plan(athleteA);
        var runB = await Plan(await AthleteOf(b));
        await Nights(athleteA, i => i < 7 ? Below(0.75) : Baseline(i));

        Assert.NotNull(Card(await (await a.Get(runA)).ReadHtml()));
        AssertNoCard(await (await b.Get(runB)).ReadHtml());
        Assert.Equal(HttpStatusCode.NotFound, (await b.Get($"{runA}?adjust=lighten")).StatusCode);
    }

    // Last night arrives from Open Wearables through the hourly pass (#877, #907): short, it suggests lightening the WOD.
    [Fact]
    public async Task Last_night_drawn_from_Open_Wearables_is_read_as_short()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);
        await Nights(athlete, i => i < 7 ? 60 : Baseline(i), from: 1);
        var user = Guid.NewGuid();
        var now = _app.Time.GetUtcNow();
        await Execute(db => db.Database.ExecuteSqlAsync($"update athletes set wearables_user_id = {user}, polar_connected_at = {now} where id = {athlete}"));
        _wearables.PolarConnections[user] = ("active", now);
        var end = new DateTimeOffset(_app.Time.GetUtcNow().UtcDateTime.Date.AddHours(5), TimeSpan.Zero);
        _wearables.PolarNight(user, end.AddHours(-5), end, rmssd: 60);
        await _app.Services.GetRequiredService<PolarArchive>().ReadAll(TestContext.Current.CancellationToken);

        var page = await (await browser.Get(run)).ReadHtml();

        Assert.Equal("Alléger le WOD", page.QuerySelector("#run-start .actionbar a[data-prep]")!.TextContent);
        Assert.Equal("Dernière nuit\u202f: 5 h 00, pour 7 h 30 d’habitude.", Card(page)!.QuerySelector("svg[role=img]")!.GetAttribute("aria-label"));
    }

    // ADR 0025: each adjustment of a plan of today is copied to the phone, so that it opens without a network.
    [Fact]
    public async Task The_adjusted_plans_of_today_are_copied_for_offline()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var run = await Plan(await AthleteOf(browser));

        var listed = await (await browser.Get("/offline/pages")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.All(Codes, code => Assert.Contains($"\"{run}?adjust={code}\"", listed, StringComparison.Ordinal));
    }

    private static readonly string[] Codes = ["lighten", "recover", "wod"];

    private static IElement? Card(IDocument page) => page.QuerySelector("#run-start section[aria-labelledby=prep-title]");

    private static void AssertNoCard(IDocument page)
    {
        Assert.Null(Card(page));
        Assert.Empty(page.QuerySelectorAll("[data-prep]"));
        var begin = page.QuerySelector("#run-begin")!;
        Assert.Equal("Commencer", begin.TextContent);
        Assert.True(begin.ClassList.Contains("btn-primary"));
    }

    private static double Baseline(int daysAgo) => daysAgo % 2 == 0 ? 60 * Math.Exp(0.1) : 60 * Math.Exp(-0.1);

    /// <summary>A recent RMSSD so many SD below the baseline.</summary>
    private static double Below(double deviations) => 60 * Math.Exp(-deviations * Sd);

    private static async Task<Guid> AthleteOf(HttpClient browser) => Guid.Parse(Assert.Single((await browser.Get("/profile")).Headers.GetValues("Chalker-Athlete")));

    /// <summary>The nights of <paramref name="count"/> days from <paramref name="from"/> days ago, of 7 h 30 but the last one.</summary>
    private async Task Nights(Guid athlete, Func<int, double?> rmssd, double lastHours = 7.5, int from = 0, int count = 35)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await using var db = new ChalkerDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
        for (var i = from; i < count; i++)
        {
            var wake = Today.AddDays(-i);
            var end = new DateTimeOffset(wake.ToDateTime(new TimeOnly(6, 0)), TimeSpan.Zero);
            var seconds = (int)((i == 0 ? lastHours : 7.5) * 3600);
            db.Nights.Add(Night.Draw(WearableRecord.Polar, wake, [$"night-{i}"], end.AddSeconds(-seconds), end, seconds, rmssd(i), 50));
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A plan of Back squat 3 × 3 @ 100 kg and a Renfo of KB Row 10 @ 24 kg; its run's address.</summary>
    private async Task<string> Plan(Guid athlete, DateTime? at = null)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await using var db = new ChalkerDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
        var squat = (await db.Movements.SingleAsync(m => m.NameKey == "back squat", TestContext.Current.CancellationToken)).Id;
        var row = (await db.Movements.SingleAsync(m => m.NameKey == "kb row", TestContext.Current.CancellationToken)).Id;
        var performed = at ?? LocalNow.AddMinutes(1);
        var (input, errors) = SessionInput.Validate(performed, null,
            [
                new PartFields(PartType.Strength, null, CapMinutes: "15", Lifts: [squat], Sets: [new("3", "100"), new("3", "100"), new("3", "100")]),
                new PartFields(PartType.Accessory, null, Movements: [new LineFields(row, "10", [new QuantityFields("kg", "24")])]),
            ],
            performed.AddMinutes(-5), planned: true);
        Assert.Empty(errors);
        var session = Session.Create(input!, _app.Time.GetUtcNow());
        db.Sessions.Add(session);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return $"/sessions/{session.Id}/run";
    }

    private async Task<Session> Saved(Guid athlete)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await using var db = new ChalkerDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
        return await db.Sessions.AsNoTracking()
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task Execute(Func<ChalkerDbContext, Task<int>> command)
    {
        using var scope = _app.Services.CreateScope();
        await command(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }
}
