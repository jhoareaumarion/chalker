using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #650, ADR 0049: « Lancer » on a plan holding a WOD runs it, and the end of the run asks its score.
public sealed class RunWodTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    [Fact]
    public async Task A_wod_is_one_step_with_its_lines_and_its_score_card_has_the_fields_of_the_form()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, _, _) = await Plan(browser);

        // The card of the plan offers « Lancer » from its day on.
        var card = await (await browser.Get(run[..^"/run".Length])).ReadHtml();
        Assert.Equal(run, card.QuerySelector("main .run-chip")!.GetAttribute("href"));
        var page = await (await browser.Get(run)).ReadHtml();

        Assert.Equal(["amrap", "fortime", "emom"], page.QuerySelectorAll("li[data-part]").Select(p => p.GetAttribute("data-wod")));
        var steps = page.QuerySelectorAll("li[data-step]").ToList();
        Assert.Equal(["wod", "rest", "wod", "rest", "wod"], steps.Select(s => s.GetAttribute("data-kind")));
        Assert.Equal(
            [("AMRAP 14 min", "Le plus de tours possible"), ("For Time · cap 12 min", "Le plus vite possible"), ("EMOM 10 × 1 min", "Chaque minute")],
            steps.Where(s => s.GetAttribute("data-kind") == "wod").Select(s => (s.GetAttribute("data-name"), s.GetAttribute("data-detail"))));
        Assert.Equal(["840", "720", "600"], steps.Where(s => s.GetAttribute("data-kind") == "wod").Select(s => s.GetAttribute("data-cost")));
        var lines = page.QuerySelector("li[data-part] [data-wod-lines]")!;
        Assert.Equal("Un tour", lines.QuerySelector(".part-kind")!.TextContent);
        Assert.Equal(["15 Wall ball – 9 kg", "10 Burpee", "Row erg – 15 cal"], lines.QuerySelectorAll(".movement-lines li").Select(l => l.TextContent.Trim()));
        // #717: the tiles of a round the recap shows, and the figures it draws.
        Assert.Equal(["Wall ball", "Burpee", "Row erg"], page.QuerySelector("li[data-part]")!.QuerySelectorAll("[data-wod-tiles] li").Select(l => l.GetAttribute("data-name")));
        Assert.StartsWith("15 · 9", page.QuerySelector("li[data-part] [data-wod-tiles] li")!.TextContent);
        Assert.NotNull(page.QuerySelector("svg[data-figure-defs] symbol#fig-wall-ball"));
        // The rower of the WOD is in what to gather.
        Assert.NotNull(page.QuerySelector("#run-start [data-equipment]"));

        var cards = page.QuerySelectorAll("#run-score [data-score]").ToList();
        Assert.Equal(["AMRAP A · 14 min", "For Time B · cap 12 min", "EMOM C · 10 × 1 min"], cards.Select(c => c.GetAttribute("data-title")));
        Assert.All(cards, c => Assert.True(c.QuerySelector("fieldset")!.HasAttribute("disabled")));
        Assert.Equal(["Wall ball", "Burpee", "Row erg"], cards[0].QuerySelectorAll(".tile-name").Select(t => t.TextContent));
        Assert.Equal(["/ 15", "/ 10", "/ 15 cal"], cards[0].QuerySelectorAll(".tile-entry .unit").Select(t => t.TextContent));
        Assert.Equal(["scores[0].LastRoundState", "scores[0].LastRoundState"], cards[0].QuerySelectorAll("input[type=radio]").Select(i => i.GetAttribute("name")));
        Assert.Equal(["finished", "capped"], cards[1].QuerySelectorAll("input[name='scores[1].Outcome']").Select(i => i.GetAttribute("value")));
        // #812: one field for the time; what is posted stays the minutes and the seconds.
        Assert.NotNull(cards[1].QuerySelector("input[data-time]:not([name])"));
        Assert.Equal(["hidden", "hidden"], cards[1].QuerySelectorAll("input[name='scores[1].TimeMin'], input[name='scores[1].TimeSec']").Select(i => i.GetAttribute("type")));
        Assert.Equal("5", cards[2].QuerySelector("input[name='scores[2].TotalReps']")!.GetAttribute("value"));
        Assert.All(cards.SelectMany(c => c.QuerySelectorAll("input[name]")), i => Assert.Equal("run-finish", i.GetAttribute("form")));
    }

    [Fact]
    public async Task The_run_saves_each_wod_with_its_type_prescription_lines_and_score_and_no_planned_set()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Plan(browser);

        var saved = await browser.Post(run, token, [.. Done(version), .. Scores()]);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(run[..^"/run".Length], saved.Headers.Location!.OriginalString);
        var id = Guid.Parse(run.Split('/')[2]);
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var session = await db.Sessions.IgnoreQueryFilters().Include(s => s.Parts).ThenInclude(p => p.Movements).AsSplitQuery().SingleAsync(s => s.Id == id, TestContext.Current.CancellationToken);
        Assert.False(session.IsPlanned);
        var parts = session.Parts.OrderBy(p => p.Position).ToList();
        var amrap = Assert.IsType<Domain.AmrapPart>(parts[0]);
        Assert.Equal((840, (int?)6, (int?)12, 3), (amrap.DurationSeconds, amrap.Rounds, amrap.ExtraReps, amrap.Lines().Count));
        var forTime = Assert.IsType<Domain.ForTimePart>(parts[1]);
        Assert.Equal((720, (int?)288, "21-15-9 thrusters, pull-ups"), (forTime.TimeCapSeconds, forTime.TimeSeconds, forTime.Description));
        var emom = Assert.IsType<Domain.EmomPart>(parts[2]);
        Assert.Equal((60, 10, (int?)48), (emom.IntervalSeconds, emom.IntervalCount, emom.TotalReps));
        Assert.Empty(await db.PlannedSets.IgnoreQueryFilters().Where(s => s.SessionId == id).ToListAsync(TestContext.Current.CancellationToken));

        var page = await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml();
        Assert.Contains("6t + 12", page.QuerySelector("main .score-hero")!.TextContent, StringComparison.Ordinal);
    }

    // #749: the end of a run asks the reps missing; a score kept by a phone from before the change is still the reps done.
    [Theory]
    [InlineData("RepsMissing", "Cap + 15 reps manquantes")]
    [InlineData("RepsAtCap", "Cap, 15 reps faites")]
    public async Task A_capped_score_of_a_run_means_what_its_page_asked(string field, string score)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Plan(browser);
        var page = await (await browser.Get(run)).ReadHtml();
        Assert.Equal("Reps manquantes", page.QuerySelector("label[for='" + page.QuerySelector("input[name='scores[1].RepsMissing']")!.Id + "']")!.TextContent);
        Assert.Null(page.QuerySelector("input[name='scores[1].RepsAtCap']"));

        var saved = await browser.Post(run, token,
        [
            .. Done(version),
            ("scores[0].Rounds", "6"), ("scores[0].LastRoundState", "full"),
            ("scores[1].Outcome", "capped"), ($"scores[1].{field}", "15"),
            ("scores[2].TotalReps", "48"),
        ]);

        Assert.Contains(score, (await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml()).QuerySelector("main .score-hero")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scores_missing_or_against_the_rules_of_the_form_are_refused_and_the_plan_stays_one()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Plan(browser);

        var missing = await (await browser.Post(run, token, Done(version))).ReadHtml();
        Assert.Equal(
        [
            "Un score de WOD est à corriger : reprends la fin de la séance.",
            "AMRAP A : Indique au moins un tour complet ou une rep.",
            "For Time B : Choisis « Terminé » ou « Cap atteint ».",
        ],
            missing.QuerySelectorAll("#run-plan .error-msg").Select(e => e.TextContent));

        var wrong = await (await browser.Post(run, token,
        [
            .. Done(version),
            ("scores[0].Rounds", "6"), ("scores[0].LastRoundState", "partial"), ("scores[0].LastRound[0]", ""), ("scores[0].LastRound[1]", ""), ("scores[0].LastRound[2]", "16"),
            ("scores[1].Outcome", "finished"), ("scores[1].TimeMin", "13"), ("scores[1].TimeSec", "0"),
            ("scores[2].TotalReps", "0"),
        ])).ReadHtml();
        Assert.Equal(
        [
            "AMRAP A : Row erg : un nombre entier de 0 à 15 cal.",
            "For Time B : Le temps dépasse le time cap. Corrige le temps ou le cap, ou choisis « Cap atteint ».",
            "EMOM C : Le résultat est un nombre entier de reps, de 1 à 99\u00a0999.",
        ],
            wrong.QuerySelectorAll("#run-plan .error-msg").Skip(1).Select(e => e.TextContent));
        Assert.Contains("AMRAP A : Row erg", wrong.QuerySelector("#run")!.GetAttribute("data-l-problem"), StringComparison.Ordinal);

        // Sent by the outbox, a refusal is not applied: the outbox shows it « refusée » with these sentences.
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(run, UriKind.Relative))
        {
            Content = new FormUrlEncodedContent([new("__RequestVerificationToken", token), new("Operation", Guid.NewGuid().ToString()), .. Done(version).Select(f => new KeyValuePair<string, string>(f.Item1, f.Item2))]),
        };
        request.Headers.Add("Chalker-Replay", "1");
        request.Headers.Add("Chalker-Queued", "1");
        var replayed = await browser.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, replayed.StatusCode);
        Assert.Contains("AMRAP A : Indique au moins un tour complet ou une rep.", (await replayed.ReadHtml()).QuerySelectorAll(".error-msg").Select(e => e.TextContent));

        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Single(list.QuerySelectorAll("li.session-fold.planned"));
    }

    [Fact]
    public async Task A_planned_benchmark_run_becomes_an_attempt_of_its_version()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", Minute(LocalNow.AddMinutes(1))),
            ("Parts[0].Type", "for_time"), ("Parts[0].CapMin", "10"), ("Parts[0].Description", "21-15-9 thrusters 43 kg, pull-ups"),
            ("Parts[0].BenchmarkKey", "fran"), ("Parts[0].BenchmarkVersion", "rx"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var run = $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run";
        var page = await (await browser.Get(run)).ReadHtml();
        Assert.Equal("Fran · Rx", page.QuerySelector("[data-step]")!.GetAttribute("data-name"));
        Assert.Equal("Fran · Rx", page.QuerySelector("#run-score [data-score]")!.GetAttribute("data-title"));

        var done = await browser.Post(run, await browser.AntiforgeryToken(run),
            ("version", page.QuerySelector("input[name=version]")!.GetAttribute("value")!), ("results[0].Step", "0"),
            ("scores[0].Outcome", "finished"), ("scores[0].TimeMin", "4"), ("scores[0].TimeSec", "31"));

        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);
        var attempt = await (await browser.Get(done.Headers.Location!.OriginalString)).ReadHtml();
        Assert.NotNull(attempt.QuerySelector("[data-comparison]"));
        Assert.Contains("4:31", attempt.QuerySelector("main .score-hero")!.TextContent, StringComparison.Ordinal);
    }

    private static string Minute(DateTime at) => at.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    /// <summary>Every WOD step done: one result each, the steps being 0, 1 and 2.</summary>
    private static (string, string)[] Done(string version) =>
        [("version", version), ("results[0].Step", "0"), ("results[1].Step", "1"), ("results[2].Step", "2")];

    private static (string, string)[] Scores() =>
    [
        ("scores[0].Rounds", "6"), ("scores[0].LastRoundState", "partial"), ("scores[0].LastRound[0]", "12"), ("scores[0].LastRound[1]", ""), ("scores[0].LastRound[2]", ""),
        ("scores[1].Outcome", "finished"), ("scores[1].TimeMin", "4"), ("scores[1].TimeSec", "48"),
        ("scores[2].TotalReps", "48"),
    ];

    /// <summary>A plan due in a minute of an AMRAP with three lines, a For Time and an EMOM, with no score.</summary>
    private async Task<(string Run, string Version, string Token)> Plan(HttpClient browser)
    {
        string wallBall, burpee, row;
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            async Task<string> Id(string key) => (await db.Movements.SingleAsync(m => m.NameKey == key, TestContext.Current.CancellationToken)).Id.ToString();
            (wallBall, burpee, row) = (await Id("wall ball"), await Id("burpee"), await Id("row erg"));
        }

        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", Minute(LocalNow.AddMinutes(1))),
            ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "14"),
            ("Parts[0].Movements[0]", wallBall), ("Parts[0].Reps[0]", "15"), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "9"),
            ("Parts[0].Movements[1]", burpee), ("Parts[0].Reps[1]", "10"),
            ("Parts[0].Movements[2]", row), ("Parts[0].Qty[1].Line", "2"), ("Parts[0].Qty[1].Unit", "cal"), ("Parts[0].Qty[1].Value", "15"),
            ("Parts[1].Type", "for_time"), ("Parts[1].CapMin", "12"), ("Parts[1].Description", "21-15-9 thrusters, pull-ups"),
            ("Parts[2].Type", "emom"), ("Parts[2].IntervalSeconds", "60"), ("Parts[2].IntervalCount", "10"), ("Parts[2].Movements[0]", burpee), ("Parts[2].Reps[0]", "5"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var run = $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run";
        var page = await (await browser.Get(run)).ReadHtml();
        return (run, page.QuerySelector("input[name=version]")!.GetAttribute("value")!, await browser.AntiforgeryToken(run));
    }
}
