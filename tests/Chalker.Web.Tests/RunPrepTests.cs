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
    public async Task Within_the_band_the_card_is_one_folded_line_with_Commencer_as_the_one_button()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);
        await Nights(athlete, i => i < 7 ? 60 : Baseline(i));

        var page = await (await browser.Get(run)).ReadHtml();

        var card = page.QuerySelector("#run-start details.prep-fold[data-prep]")!;
        Assert.Equal(["Avant ta séance", "Séance normale", "VFC et nuit dans tes valeurs", "Polar"], card.QuerySelectorAll("summary .prep-sum > span").Select(e => e.TextContent));
        Assert.Equal("Pourquoi", card.QuerySelector(".prep-section")!.TextContent);
        Assert.Equal(["Ta VFC est dans tes valeurs", "Ta nuit est habituelle"], card.QuerySelectorAll(".prep-finding-head strong").Select(e => e.TextContent));
        Assert.Equal(["prep-mark-ok", "prep-mark-ok"], card.QuerySelectorAll(".prep-mark").Select(e => e.ClassList.Single(c => c.StartsWith("prep-mark-", StringComparison.Ordinal))));
        Assert.Equal(["60 ms sur 7 nuits, 0\u202f%", "habituel 57–63 ms", "7h30 de sommeil · habituel 7h30"], card.QuerySelectorAll(".prep-facts-line").Select(e => e.TextContent));
        // Bedtime 23h30 to wake-up 7h in Paris, every night, the 7 of them; the usual window is the same.
        Assert.Equal("Dernière nuit\u202f: 7h30, habituelle, de 23h30 à 7h\u202f; 7h30 d’habitude, de 23h30 à 7h\u202f; les 6 nuits d’avant\u202f: " + string.Join(", ", Enumerable.Repeat("23h30 à 7h", 6)) + ".", card.QuerySelector("svg.prep-bars")!.GetAttribute("aria-label"));
        Assert.Equal("Habituel\u202f: 23h30\u00a0– 7h", card.QuerySelector(".prep-legend")!.TextContent);
        Assert.Equal(["22h", "2h", "6h", "10h"], card.QuerySelectorAll("svg.prep-bars .prep-grid + .prep-axis").Select(e => e.TextContent));
        Assert.Equal(["23h30", "7h"], card.QuerySelectorAll("svg.prep-bars .prep-bar-time").Select(e => e.TextContent));
        Assert.Equal(7, card.QuerySelectorAll("svg.prep-bars .prep-bar").Length);
        Assert.Single(card.QuerySelectorAll("svg.prep-bars .prep-bar-last"));
        Assert.Null(card.QuerySelector(".prep-why"));
        Assert.Null(card.GetAttribute("open"));
        Assert.Null(page.QuerySelector("#run-start .actionbar a"));
        var begin = page.QuerySelector("#run-begin")!;
        Assert.Equal("Commencer", begin.TextContent);
        Assert.True(begin.ClassList.Contains("btn-primary"));
    }

    [Fact]
    public async Task Above_the_band_the_card_says_so_without_suggesting_anything()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);
        await Nights(athlete, i => i < 7 ? 75 : Baseline(i));

        var card = (await (await browser.Get(run)).ReadHtml()).QuerySelector("#run-start details.prep-fold")!;

        Assert.Equal("VFC au-dessus de tes valeurs, nuit habituelle", card.QuerySelector(".prep-reason")!.TextContent);
        Assert.Equal("Ta VFC est au-dessus de tes valeurs", card.QuerySelector(".prep-finding-head strong")!.TextContent);
        Assert.Contains("prep-mark-ok", card.QuerySelector(".prep-mark")!.ClassName, StringComparison.Ordinal);
        Assert.Null(card.GetAttribute("open"));
    }

    [Fact]
    public async Task Before_three_weeks_a_line_says_how_many_nights_are_still_needed_and_with_no_night_there_is_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);
        AssertNoCard(await (await browser.Get(run)).ReadHtml());

        // 7 recent nights, 3 of the 14 of the baseline: 11 nights are missing.
        await Nights(athlete, i => i < 7 ? 40 : Baseline(i), count: 10);
        var page = await (await browser.Get(run)).ReadHtml();
        Assert.Equal("Encore 11 nuits avant tes valeurs habituelles.Polar", page.QuerySelector("#run-start p.prep-few[data-prep]")!.TextContent);
        Assert.Null(Card(page));
        Assert.Equal("Commencer", page.QuerySelector("#run-begin")!.TextContent);

        await Execute(db => db.Nights.IgnoreQueryFilters().ExecuteDeleteAsync());
        await Nights(athlete, i => i < 7 ? 40 : Baseline(i), count: 20);
        Assert.StartsWith("Encore 1 nuit avant", (await (await browser.Get(run)).ReadHtml()).QuerySelector("#run-start p.prep-few")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Below_the_band_the_card_says_what_to_do_with_a_row_for_each_measure_and_offers_to_lighten_the_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);
        await Nights(athlete, i => i < 7 ? Below(0.75) : Baseline(i));

        var page = await (await browser.Get(run)).ReadHtml();

        var card = Card(page)!;
        Assert.NotNull(card.GetAttribute("open"));
        Assert.Equal("Allège ta séance", card.QuerySelector(".prep-title")!.TextContent);
        Assert.Equal("VFC basse sur 7 nuits", card.QuerySelector(".prep-reason")!.TextContent);
        Assert.Equal(["Pourquoi", "Ce que ça change"], card.QuerySelectorAll(".prep-section").Select(e => e.TextContent));
        var findings = card.QuerySelectorAll(".prep-finding");
        Assert.Equal(["prep-finding prep-c-hrv prep-drives", "prep-finding prep-c-sleep"], findings.Select(r => r.ClassName));
        Assert.Contains("prep-mark-down", findings[0].QuerySelector(".prep-mark")!.ClassName, StringComparison.Ordinal);
        Assert.Equal("Ta VFC est sous tes valeurs", findings[0].QuerySelector("strong")!.TextContent);
        Assert.Equal("VFC de nuit, moyenne des 7 nuits\u202f: 56 ms, basse\u202f; tes valeurs habituelles, de 57 à 63 ms.", findings[0].QuerySelector("svg.prep-mini")!.GetAttribute("aria-label"));
        Assert.Equal(["56 ms sur 7 nuits, \u22127\u202f%", "habituel 57–63 ms"], findings[0].QuerySelectorAll(".prep-facts-line").Select(e => e.TextContent));
        Assert.Equal("Charges et volume du WOD \u221225\u202f%.", card.QuerySelector(".stack-sm > p:not(.prep-few)")!.TextContent);
        var lighten = page.QuerySelector("#run-start .actionbar a.btn-primary[data-prep]")!;
        Assert.Equal(("Alléger la séance", $"{run}?adjust=lighten"), (lighten.TextContent, lighten.GetAttribute("href")));
        var begin = page.QuerySelector("#run-begin")!;
        Assert.Equal("Commencer quand même", begin.TextContent);
        Assert.False(begin.ClassList.Contains("btn-primary"));
        Assert.Equal("Commencer quand même", page.QuerySelector("#run")!.GetAttribute("data-l-begin"));
        Assert.Empty(LoggedValues.Stating(_app.Logs.Lines, "56", "57", "63"));
    }

    [Theory]
    [InlineData(1.5, 7.5, "Passe en récup active", "Passer en récup active", "recover", "VFC bien basse sur 7 nuits", new[] { "Ta VFC est bien sous tes valeurs", "Ta nuit est habituelle" }, new[] { true, false })]
    [InlineData(0, 5, "Allège le WOD", "Alléger le WOD", "wod", "Nuit courte", new[] { "Ta nuit a été courte", "Ta VFC est dans tes valeurs" }, new[] { true, false })]
    [InlineData(0.75, 5, "Allège ta séance", "Alléger la séance", "lighten", "VFC basse et nuit courte", new[] { "Ta VFC est sous tes valeurs", "Ta nuit a été courte" }, new[] { true, true })]
    public async Task Well_below_offers_active_recovery_and_a_short_night_alone_the_WOD(double below, double lastHours, string title, string button, string code, string reason, string[] sentences, bool[] arrows)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);
        await Nights(athlete, i => i < 7 ? Below(below) : Baseline(i), lastHours);

        var page = await (await browser.Get(run)).ReadHtml();

        var lighten = page.QuerySelector("#run-start .actionbar a[data-prep]")!;
        Assert.Equal((button, $"{run}?adjust={code}"), (lighten.TextContent, lighten.GetAttribute("href")));
        var card = Card(page)!;
        Assert.NotNull(card.GetAttribute("open"));
        Assert.Equal(title, card.QuerySelector(".prep-title")!.TextContent);
        Assert.Equal(reason, card.QuerySelector(".prep-reason")!.TextContent);
        Assert.Equal(sentences, card.QuerySelectorAll(".prep-finding-head strong").Select(e => e.TextContent));
        Assert.Equal(arrows, card.QuerySelectorAll(".prep-mark").Select(e => e.ClassList.Contains("prep-mark-down")));
        if (lastHours == 5)
        {
            // Bedtime 2h and wake-up 7h in Paris: the night that was cut short.
            Assert.StartsWith("Dernière nuit\u202f: 5h00, courte, de 2h à 7h\u202f; 7h30 d’habitude, de 23h30 à 7h", card.QuerySelector("svg.prep-bars")!.GetAttribute("aria-label"), StringComparison.Ordinal);
        }
    }

    // #986: the nights' chart leaves the slot of a missing night empty, and the timing is context only.
    [Fact]
    public async Task A_missing_night_leaves_its_slot_empty_and_a_shifted_night_suggests_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);
        await Nights(athlete, i => i < 7 ? 60 : Baseline(i));
        await Execute(db => db.Nights.IgnoreQueryFilters().Where(n => n.WakeDate == Today.AddDays(-3)).ExecuteDeleteAsync());

        var card = Card(await (await browser.Get(run)).ReadHtml())!;

        Assert.Equal(6, card.QuerySelectorAll("svg.prep-bars .prep-bar").Length);
        Assert.Contains("pas de données", card.QuerySelector("svg.prep-bars")!.GetAttribute("aria-label"), StringComparison.Ordinal);
        Assert.Equal("Séance normale", card.QuerySelector(".prep-title")!.TextContent);
    }

    [Fact]
    public async Task Last_night_is_drawn_with_its_times_and_the_chart_follows_the_athletes_clock()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var athlete = await AthleteOf(browser);
        var run = await Plan(athlete);
        await Nights(athlete, i => i < 7 ? 60 : Baseline(i), lastHours: 6.5);

        var card = Card(await (await browser.Get(run)).ReadHtml())!;

        // 23h30 to 7h usually, last night 0h30 to 7h in Paris: a shifted night that suggests nothing, the HRV being usual.
        Assert.Equal(["0h30", "7h"], card.QuerySelectorAll("svg.prep-bars .prep-bar-time").Select(e => e.TextContent));
        Assert.Equal("Séance normale", card.QuerySelector(".prep-title")!.TextContent);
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
        Assert.Null(card.GetAttribute("open"));
        Assert.Equal("Séance allégée", card.QuerySelector(".prep-title")!.TextContent);
        Assert.Equal(["Pourquoi", "Ce qui a changé"], card.QuerySelectorAll(".prep-section").Select(e => e.TextContent));
        Assert.Equal("Charges et volume du WOD \u221225\u202f%, détail ci-dessous.", card.QuerySelector(".prep-why")!.TextContent);
        Assert.Equal(run, card.QuerySelector("[data-prep] a")!.GetAttribute("href"));
        Assert.Equal(2, card.QuerySelectorAll(".prep-finding").Length);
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

        var card = Card(page)!;
        Assert.Equal("Récup active", card.QuerySelector(".prep-title")!.TextContent);
        Assert.Equal("La séance est remplacée par 20 minutes faciles.", card.QuerySelector(".prep-why")!.TextContent);
        Assert.Empty(card.QuerySelectorAll(".prep-finding"));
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
        // The day of Paris: just after midnight there, the UTC day is still the day before.
        var end = new DateTimeOffset(Today.ToDateTime(new(5, 0)), TimeSpan.Zero);
        _wearables.PolarNight(user, end.AddHours(-5), end, rmssd: 60);
        await _app.Services.GetRequiredService<WatchArchive>().ReadAll(TestContext.Current.CancellationToken);

        var page = await (await browser.Get(run)).ReadHtml();

        Assert.Equal("Alléger le WOD", page.QuerySelector("#run-start .actionbar a[data-prep]")!.TextContent);
        Assert.Contains("Dernière nuit\u202f: 5h00, courte", Card(page)!.QuerySelector("svg.prep-bars")!.GetAttribute("aria-label"), StringComparison.Ordinal);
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

    private static IElement? Card(IDocument page) => page.QuerySelector("#run-start details.prep-fold");

    private static void AssertNoCard(IDocument page)
    {
        Assert.Null(Card(page));
        Assert.Null(page.QuerySelector("#run-start .prep-fold, #run-start .prep-few"));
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
