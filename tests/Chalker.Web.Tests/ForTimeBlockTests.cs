using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #744, ADR 0053: a For Time made of blocks of rounds says them everywhere, and the session form keeps them.
public sealed class ForTimeBlockTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Blocks = "3: deadlift 10 80, box jump 15 60 | 2: thruster 20 40";
    private static readonly (string Key, string Reps, string Unit, string Value, int Block)[] Asked = [("deadlift", "10", "kg", "80", 0), ("box jump", "15", "cm", "60", 0), ("thruster", "20", "kg", "40", 1)];
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_card_and_the_page_say_the_blocks_and_their_rounds()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", [.. await Lines("3", "2"), .. Capped]);

        Assert.Equal($"{Blocks} / 900 Capped  15 ", await Stored());
        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal(["3 rounds", "10 Deadlift – 80 kg", "15 Box jump – 60 cm", "Puis 2 rounds", "20 Thruster – 40 kg"], Said(page.QuerySelector("main")!));
        Assert.Equal("Cap + 15 reps manquantes", page.QuerySelector("main .score-hero .num")!.TextContent.Replace('\u00a0', ' '));
        Assert.DoesNotContain("/benchmark", page.QuerySelector("main")!.InnerHtml, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get($"/sessions/{Html.SessionId(card)}/parts/0/benchmark")).StatusCode);
        Assert.Equal(["3 × 10", "3 × 15", "2 × 20"], await Tiles(browser));
    }

    [Fact]
    public async Task Three_blocks_of_one_round_are_said_one_by_one()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var fields = (await Lines("1", "1")).Append(("Parts[0].Description", "Sans pause")).ToArray();
        var page = await (await browser.Get(await Save(browser, "2026-12-03T18:30", [.. fields, .. Capped]))).ReadHtml();

        Assert.Equal(["Sans pause", "1 round", "10 Deadlift – 80 kg", "15 Box jump – 60 cm", "Puis 1 round", "20 Thruster – 40 kg"], Said(page.QuerySelector("main")!));
        Assert.Equal(["10", "15", "20"], await Tiles(browser));
    }

    [Fact]
    public async Task A_movement_without_reps_says_its_rounds_on_its_tile()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var fields = (await Lines("3", "2")).Select(f => f.Item1 == "Parts[0].Reps[0]" || f.Item1 == "Parts[0].Qty[0].Value" ? (f.Item1, "") : f).ToArray();
        await Save(browser, "2026-12-03T18:30", [.. fields, .. Capped]);

        Assert.Equal(["3 rounds", "3 × 15", "2 × 20"], await Tiles(browser));
    }

    [Fact]
    public async Task A_for_time_of_before_reads_and_is_edited_as_before()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", [.. await Lines(), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "13"), ("Parts[0].TimeSec", "42")]);

        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal(["10 Deadlift – 80 kg", "15 Box jump – 60 cm", "20 Thruster – 40 kg"], Said(page.QuerySelector("main")!));
        Assert.Contains("/benchmark", page.QuerySelector("main")!.InnerHtml, StringComparison.Ordinal);
        Assert.Equal(["10", "15", "20"], await Tiles(browser));
        var edit = await (await browser.Get(Html.EditPath(card))).ReadHtml();
        Assert.Null(edit.QuerySelector("#session-form [data-blocks], #session-form [data-block]"));
        var before = await Stored();
        Assert.Equal("1: deadlift 10 80, box jump 15 60, thruster 20 40 / 900 Finished 822  ", before);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, Html.EditPath(card), Fields(edit))).StatusCode);
        Assert.Equal(before, await Stored());

        var run = await (await browser.Get(RunOf(await Save(browser, Soon(), await Lines())))).ReadHtml();
        Assert.Equal(["Le WOD", "10 Deadlift – 80 kg", "15 Box jump – 60 cm", "20 Thruster – 40 kg"], Said(run.QuerySelector("[data-wod-lines]")!));
    }

    // #791: a For Time done several times is in rounds; a page or a queued entry from before still posts its count.
    [Fact]
    public async Task The_form_asks_the_rounds_of_a_for_time_and_takes_the_count_of_before_as_them()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        (string, string)[] done = [.. await Lines(), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "13"), ("Parts[0].TimeSec", "42")];
        var card = await Save(browser, "2026-12-03T18:30", [.. done, ("Parts[0].SoleRounds", "12")]);
        const string Saved = "12: deadlift 10 80, box jump 15 60, thruster 20 40 / 900 Finished 822  ";
        Assert.Equal(Saved, await Stored());

        var edit = await (await browser.Get(Html.EditPath(card))).ReadHtml();
        Assert.Equal("Nombre de rounds", edit.QuerySelector("label[for=p1-b1-rounds]")!.TextContent);
        Assert.Null(edit.QuerySelector("[name='Parts[0].SoleRounds']"));
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, Html.EditPath(card), Fields(edit))).StatusCode);
        Assert.Equal(Saved, await Stored());

        var refused = await (await Post(browser, Html.EditPath(card), [.. Fields(edit).Where(f => !f.Item1.Contains("Block", StringComparison.Ordinal)), ("Parts[0].SoleRounds", "100")])).ReadHtml();
        Assert.Equal("100", refused.QuerySelector("#p1-b1-rounds")!.GetAttribute("value"));
        Assert.Contains("1 à 99", refused.QuerySelector("#p1-b1-rounds-err")!.TextContent, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, Html.EditPath(card), [.. Fields(edit).Where(f => !f.Item1.Contains("Block", StringComparison.Ordinal) && f.Item1 != "Parts[0].Times"), ("Parts[0].Times", "3")])).StatusCode);
        Assert.Equal("3" + Saved[2..], await Stored());
    }

    [Fact]
    public async Task An_attempt_of_a_benchmark_keeps_its_mark_and_is_compared_as_before()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        (string, string)[] fran = [.. await Lines(), ("Parts[0].BenchmarkKey", "fran"), ("Parts[0].BenchmarkVersion", "rx"), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "4")];
        await Save(browser, "2026-12-02T18:30", [.. fran, ("Parts[0].TimeSec", "30")]);
        var card = await Save(browser, "2026-12-03T18:30", [.. fran, ("Parts[0].TimeSec", "00")]);

        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Contains("Fran", page.QuerySelector("main .part-kind")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("4:30", page.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, Html.EditPath(card), Fields(await (await browser.Get(Html.EditPath(card))).ReadHtml()))).StatusCode);
        Assert.Equal(page.QuerySelector("main")!.TextContent, (await (await browser.Get(card)).ReadHtml()).QuerySelector("main")!.TextContent);
    }

    [Fact]
    public async Task The_edit_form_keeps_and_corrects_the_blocks_and_a_copy_has_them()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", [.. await Lines("3", "2"), .. Capped]);
        var before = await Stored();
        var path = Html.EditPath(card);

        var edit = await (await browser.Get(path)).ReadHtml();
        Assert.Equal(["3", "2"], Rounds(edit));
        Assert.Equal(["Bloc 1", "Bloc 1", "Bloc 2"], edit.QuerySelectorAll("#partie-1 .mv-head .tag").Select(t => t.TextContent));
        // A line does not leave its block.
        Assert.Equal([true, false, true], edit.QuerySelectorAll("#partie-1 [data-act=mv-up]").Select(b => b.HasAttribute("disabled")));
        Assert.Equal([false, true, true], edit.QuerySelectorAll("#partie-1 [data-act=mv-down]").Select(b => b.HasAttribute("disabled")));
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, path, Fields(edit))).StatusCode);
        Assert.Equal(before, await Stored());
        Assert.Equal(["3", "2"], Rounds(await (await browser.Get($"/sessions/new?from={Html.SessionId(card)}")).ReadHtml()));

        (string, string)[] With(string last) => [.. Fields(edit).Select(f => f.Item1 == "Parts[0].BlockRounds[1]" ? (f.Item1, last) : f)];
        var wrong = await (await Post(browser, path, With("100"))).ReadHtml();
        Assert.Equal("true", wrong.QuerySelector("#p1-b2-rounds")!.GetAttribute("aria-invalid"));
        Assert.Contains("Le nombre de rounds va de 1 à 99.", wrong.QuerySelector("#p1-b2-rounds-err")!.TextContent, StringComparison.Ordinal);
        Assert.Contains(wrong.QuerySelectorAll(".error-summary a"), a => a.GetAttribute("href") == "#p1-b2-rounds");
        Assert.Equal(before, await Stored());
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, path, With("4"))).StatusCode);
        Assert.Equal(before.Replace("2: thruster", "4: thruster", StringComparison.Ordinal), await Stored());
    }

    [Fact]
    public async Task The_run_of_a_plan_shows_the_blocks_and_its_score_keeps_them()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var run = RunOf(await Save(browser, Soon(), await Lines("3", "2")));
        Assert.Equal($"{Blocks} / 900    ", await Stored());

        var page = await (await browser.Get(run)).ReadHtml();
        Assert.Equal(["3 rounds", "10 Deadlift – 80 kg", "15 Box jump – 60 cm", "Puis 2 rounds", "20 Thruster – 40 kg"], Said(page.QuerySelector("[data-wod-lines]")!));
        Assert.Equal(["3 × 10 · 80 kg", "3 × 15 · 60 cm", "2 × 20 · 40 kg"], page.QuerySelectorAll("[data-wod-tiles] li").Select(t => t.TextContent.Replace('\u00a0', ' ').Trim()));

        var saved = await Post(browser, run,
            ("version", page.QuerySelector("input[name=version]")!.GetAttribute("value")!), ("results[0].Step", "0"), ("scores[0].Outcome", "capped"), ("scores[0].RepsMissing", "15"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal($"{Blocks} / 900 Capped  15 ", await Stored());
    }

    [Fact]
    public async Task A_refused_post_of_the_steps_names_the_rounds_of_the_block()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var refused = await (await Post(browser, "/sessions/new/steps", [("Date", "2026-12-03T18:30"), ("Steps", "{}"), .. await Lines("3", "0"), .. Capped])).ReadHtml();

        Assert.Equal("p1-b2-rounds", Assert.Single(refused.QuerySelectorAll("[data-refused] li")).GetAttribute("data-field"));
    }

    private static readonly (string, string)[] Capped = [("Parts[0].Outcome", "capped"), ("Parts[0].RepsMissing", "15")];

    private static IEnumerable<string?> Rounds(IHtmlDocument form) => form.QuerySelectorAll("#session-form [data-blocks] input").Select(i => i.GetAttribute("value"));

    // The headings and the lines, in the order of the page.
    private static string[] Said(AngleSharp.Dom.IElement root) =>
        [.. root.QuerySelectorAll("h3.label, h3.part-label, .movement-lines .line-body, .movement-lines .wod-line").Select(t => t.TextContent.Replace('\u00a0', ' ').Trim())];

    private static async Task<string[]> Tiles(HttpClient browser) =>
        [.. (await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("li.session-fold .tile .tile-scheme").Select(t => t.TextContent.Replace('\u00a0', ' '))];

    private static string RunOf(string card) => $"/sessions/{Html.SessionId(card)}/run";

    private string Soon() => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow().AddMinutes(1), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).ToString("yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture);

    private static async Task<HttpResponseMessage> Post(HttpClient browser, string path, params (string, string)[] fields) =>
        await browser.Post(path, await browser.AntiforgeryToken(path), fields);

    private static async Task<string> Save(HttpClient browser, string date, (string, string)[] fields)
    {
        var saved = await Post(browser, "/sessions/new/steps", [("Date", date), ("Steps", "{}"), .. fields]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        return saved.Headers.Location!.OriginalString;
    }

    // As « WOD libre » posts them, with the rounds of each block; without any, as the session form does.
    private async Task<(string, string)[]> Lines(params string[] rounds)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var movements = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements;
        var fields = new List<(string, string)> { ("Parts[0].Type", "for_time"), ("Parts[0].CapMin", "15"), ("Parts[0].Times", "1") };
        fields.AddRange(rounds.Select((r, b) => ($"Parts[0].BlockRounds[{b}]", r)));
        foreach (var (i, (key, reps, unit, value, block)) in Asked.Index())
        {
            var id = (await movements.SingleAsync(m => m.NameKey == key, TestContext.Current.CancellationToken)).Id.ToString();
            fields.AddRange([($"Parts[0].Movements[{i}]", id), ($"Parts[0].Reps[{i}]", reps), ($"Parts[0].Qty[{i}].Line", $"{i}"), ($"Parts[0].Qty[{i}].Unit", unit), ($"Parts[0].Qty[{i}].Value", value)]);
            if (rounds.Length > 0)
            {
                fields.Add(($"Parts[0].BlockOf[{i}]", $"{block}"));
            }
        }

        return [.. fields];
    }

    private async Task<string> Stored()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var parts = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Set<SessionPart>().IgnoreQueryFilters()
            .Include(p => p.Movements).ThenInclude(m => m.Quantities).Include(p => p.Movements).ThenInclude(m => m.Movement).ToListAsync(TestContext.Current.CancellationToken);
        var part = Assert.IsType<ForTimePart>(Assert.Single(parts));
        return string.Join(" | ", part.Blocks().Select(b => $"{b.Rounds}: {string.Join(", ", b.Lines.Select(l => $"{l[0].Movement!.NameKey} {l[0].Reps} {l[0].Quantities.Single().Value:0}"))}"))
            + $" / {part.TimeCapSeconds} {part.Outcome} {part.TimeSeconds} {part.RepsMissing} {part.RepsAtCap}";
    }

    // What a browser without script posts of the form.
    private static (string, string)[] Fields(IHtmlDocument page) =>
    [
        .. page.QuerySelectorAll("#session-form [name]").Where(f => !f.HasAttribute("disabled") && f.Closest("template, fieldset[disabled]") is null && f.GetAttribute("name") != "__RequestVerificationToken").SelectMany(f => f switch
        {
            IHtmlInputElement { Type: "radio" or "checkbox", IsChecked: false } => [],
            IHtmlInputElement input => [(input.Name!, input.Value ?? "")],
            IHtmlSelectElement select => [(select.Name!, select.Value ?? "")],
            IHtmlTextAreaElement area => [(area.Name!, area.Value ?? "")],
            _ => Array.Empty<(string, string)>(),
        }),
    ];
}
