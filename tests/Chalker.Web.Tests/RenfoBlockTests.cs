using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #746, ADR 0053: a Renfo made of blocks of rounds says them everywhere, a movement is in reps or in time, and the session
// form keeps them. A Renfo of before, with its number of times, is read, edited and run as before.
public sealed class RenfoBlockTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Blocks = "3: db row 12 22.5kg, plank 45s | 2: push-up 30s, row erg 60s";

    // key, reps, unit, value, block: a rep line with its load, then movements held for a time, one of which has no unit of its own.
    private static readonly (string Key, string Reps, string Unit, string Value, int Block)[] Asked =
        [("db row", "12", "kg", "22.5", 0), ("plank", "", "s", "45", 0), ("push-up", "", "s", "30", 1), ("row erg", "", "s", "60", 1)];

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_card_and_the_page_say_the_rounds_and_each_movement_in_reps_or_in_time()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", await Lines("3", "2"));

        Assert.Equal(Blocks, await Stored());
        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal(["3 rounds", "12 DB Row – 22,5 kg", "Plank – 45 s", "Puis 2 rounds", "Push-up – 30 s", "Row erg – 60 s"], Said(page.QuerySelector("main")!));
        Assert.Equal("Renfo", page.QuerySelector("main .part-kind")!.TextContent.Trim());
        Assert.Equal(["3 × 12", "3 × 45 s", "2 × 30 s", "2 × 60 s"], await Tiles(browser));
    }

    [Fact]
    public async Task One_block_is_the_renfo_of_before_with_its_number_of_times()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", await TimesLines("9", "4"));

        Assert.Equal("4 / null / 1", await StoredTimes());
        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal("4× Renfo", page.QuerySelector("main .part-kind")!.TextContent.Trim());
        Assert.Equal(["12 DB Row – 22,5 kg", "Plank – 45 s", "Push-up – 30 s", "Row erg – 60 s"], Said(page.QuerySelector("main")!));
        var edit = await (await browser.Get(Html.EditPath(card))).ReadHtml();
        Assert.Null(edit.QuerySelector("#session-form [data-blocks]"));
        Assert.Equal("4", edit.QuerySelector("#p1-times")!.GetAttribute("value"));
    }

    [Fact]
    public async Task More_than_ten_rounds_of_one_block_keep_the_block()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Save(browser, "2026-12-03T18:30", await Lines("12"));

        Assert.Equal("1 / 12 / 1", await StoredTimes());
    }

    [Fact]
    public async Task The_edit_form_keeps_the_blocks_and_every_line_as_it_was_in_reps_or_in_time()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", await Lines("3", "2"));
        var before = await Stored();
        var path = Html.EditPath(card);

        var edit = await (await browser.Get(path)).ReadHtml();
        Assert.Equal(["3", "2"], Rounds(edit));
        Assert.Equal(["Bloc 1", "Bloc 1", "Bloc 2", "Bloc 2"], edit.QuerySelectorAll("#partie-1 .mv-head .tag").Select(t => t.TextContent));
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, path, Fields(edit))).StatusCode);
        Assert.Equal(before, await Stored());

        var again = await (await browser.Get(path)).ReadHtml();
        (string, string)[] With(string last) => [.. Fields(again).Select(f => f.Item1 == "Parts[0].BlockRounds[1]" ? (f.Item1, last) : f)];
        var wrong = await (await Post(browser, path, With("100"))).ReadHtml();
        Assert.Equal("true", wrong.QuerySelector("#p1-b2-rounds")!.GetAttribute("aria-invalid"));
        Assert.Equal(before, await Stored());
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, path, With("4"))).StatusCode);
        Assert.Equal(before.Replace("| 2: push-up", "| 4: push-up", StringComparison.Ordinal), await Stored());
    }

    [Fact]
    public async Task A_copy_has_the_blocks_and_the_lines_in_time()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", await Lines("3", "2"));

        var copy = await (await browser.Get($"/sessions/new?from={Html.SessionId(card)}")).ReadHtml();

        Assert.Equal(["3", "2"], Rounds(copy));
        var saved = await Post(browser, "/sessions/new", [.. Fields(copy).Where(f => f.Item1 != "Date"), ("Date", "2026-12-04T18:30")]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal([Blocks, Blocks], await StoredAll());
    }

    // A Renfo as the long form has always posted it: its times, no block. Nothing of it changes.
    [Fact]
    public async Task A_renfo_of_before_is_read_edited_and_run_as_before()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", await TimesLines("3"));
        var before = await Stored();

        Assert.Equal("3: db row 12 22.5kg, plank 45s, push-up 30s, row erg 60s", before);
        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal("3× Renfo", page.QuerySelector("main .part-kind")!.TextContent.Trim());
        Assert.Equal(["12 DB Row – 22,5 kg", "Plank – 45 s", "Push-up – 30 s", "Row erg – 60 s"], Said(page.QuerySelector("main")!));
        Assert.Equal(["12", "45 s", "30 s", "60 s"], await Tiles(browser));
        var edit = await (await browser.Get(Html.EditPath(card))).ReadHtml();
        Assert.Null(edit.QuerySelector("#session-form [data-blocks], #session-form [data-block]"));
        Assert.Equal("3", edit.QuerySelector("#p1-times")!.GetAttribute("value"));
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, Html.EditPath(card), Fields(edit))).StatusCode);
        Assert.Equal(before, await Stored());

        var run = await (await browser.Get(RunOf(await Save(browser, Soon(), await TimesLines("3"))))).ReadHtml();
        var steps = run.QuerySelectorAll("[data-step]").ToList();
        Assert.Equal(12, steps.Count);
        Assert.All(steps, s => Assert.Equal("3", s.GetAttribute("data-rounds")));
        Assert.Equal([1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3], steps.Select(s => int.Parse(s.GetAttribute("data-round")!, CultureInfo.InvariantCulture)));
    }

    [Fact]
    public async Task The_run_of_a_plan_goes_through_the_rounds_of_every_block_and_keeps_the_blocks_when_done_as_written()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var run = RunOf(await Save(browser, Soon(), await Lines("3", "2")));
        Assert.Equal(Blocks, await Stored());

        var page = await (await browser.Get(run)).ReadHtml();
        var steps = page.QuerySelectorAll("[data-step]").ToList();
        Assert.Equal(["Renfo A"], page.QuerySelectorAll("li[data-part]").Select(p => p.GetAttribute("data-title")));
        Assert.All(steps, s => Assert.Equal("5", s.GetAttribute("data-rounds")));
        Assert.Equal([1, 1, 2, 2, 3, 3, 4, 4, 5, 5], steps.Select(s => int.Parse(s.GetAttribute("data-round")!, CultureInfo.InvariantCulture)));
        Assert.Equal(["set", "timed", "set", "timed", "set", "timed", "timed", "timed", "timed", "timed"], steps.Select(s => s.GetAttribute("data-kind")));
        Assert.Equal(["DB Row", "Plank", "DB Row", "Plank", "DB Row", "Plank", "Push-up", "Row erg", "Push-up", "Row erg"], steps.Select(s => s.GetAttribute("data-name")));

        var saved = await Post(browser, run, [("version", page.QuerySelector("input[name=version]")!.GetAttribute("value")!), .. Results(steps)]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(Blocks, await Stored());
        Assert.Empty((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("li.session-fold.planned"));
    }

    // What was done is kept set by set, one for each round done, as for a Renfo of before.
    [Fact]
    public async Task A_run_that_changes_something_keeps_each_round_done_as_a_set_of_its_line()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var run = RunOf(await Save(browser, Soon(), await Lines("3", "2")));
        var page = await (await browser.Get(run)).ReadHtml();
        var steps = page.QuerySelectorAll("[data-step]").ToList();

        (string, string)[] results = [.. Results(steps).Where(r => r.Item1 != "results[0].Reps" && r.Item1 != "results[9].Step" && r.Item1 != "results[9].Reps"), ("results[0].Reps", "10")];
        var saved = await Post(browser, run, [("version", page.QuerySelector("input[name=version]")!.GetAttribute("value")!), .. results]);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal("1: db row 10 22.5kg + 12 22.5kg + 12 22.5kg, plank 45s + 45s + 45s, push-up 30s + 30s, row erg 60s", await Stored());
        Assert.Equal("1 / null / 1", await StoredTimes());
    }

    // The steps done as planned, in the order of the run.
    private static (string, string)[] Results(IEnumerable<AngleSharp.Dom.IElement> steps) => [.. steps.SelectMany((step, i) => (IEnumerable<(string, string)>)
    [
        ($"results[{i}].Step", $"{i}"),
        .. step.GetAttribute("data-reps") is { Length: > 0 } reps ? [($"results[{i}].Reps", reps)] : Array.Empty<(string, string)>(),
        .. step.GetAttribute("data-load") is { Length: > 0 } load ? [($"results[{i}].Load", load)] : Array.Empty<(string, string)>(),
    ])];

    [Fact]
    public async Task A_refused_post_of_the_steps_names_the_rounds_of_the_block()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var refused = await (await Post(browser, "/sessions/new/steps", [("Date", "2026-12-03T18:30"), ("Steps", "{}"), .. await Lines("3", "0")])).ReadHtml();

        Assert.Equal("p1-b2-rounds", Assert.Single(refused.QuerySelectorAll("[data-refused] li")).GetAttribute("data-field"));
    }

    // A movement held for a time with its load (#746): « Plank – 45 s · 10 kg ». The load is the quantity of the line and the
    // time is beside it, as « WOD libre » posts them; a pair of dumbbells in time keeps its ×2.
    private async Task<(string, string)[]> LoadedTimes(params string[] rounds)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var movements = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements;
        var fields = new List<(string, string)> { ("Parts[0].Type", "accessory"), ("Parts[0].Times", "1") };
        fields.AddRange(rounds.Select((r, b) => ($"Parts[0].BlockRounds[{b}]", r)));
        (string Key, string Reps, string Kg, bool Pair, string Seconds)[] asked =
            [("db row", "12", "", false, ""), ("plank", "", "10", false, "45"), ("db row", "", "12.5", true, "30"), ("push-up", "", "5", false, "40"), ("row erg", "", "", false, "60")];
        foreach (var (i, (key, reps, kg, pair, seconds)) in asked.Index())
        {
            var id = (await movements.SingleAsync(m => m.NameKey == key, TestContext.Current.CancellationToken)).Id.ToString();
            var q = $"Parts[0].Qty[{i}]";
            fields.AddRange([($"Parts[0].Movements[{i}]", id), ($"Parts[0].Reps[{i}]", reps), ($"{q}.Line", $"{i}")]);
            if (reps.Length > 0)
            {
                fields.AddRange([($"{q}.Unit", "kg"), ($"{q}.Value", "22.5")]);
            }
            else if (kg.Length > 0)
            {
                fields.AddRange([($"{q}.Unit", "kg"), ($"{q}.Value", kg), ($"{q}.ExtraUnit", "s"), ($"{q}.ExtraValue", seconds)]);
                if (pair)
                {
                    fields.Add(($"{q}.Pair", "true"));
                }
            }
            else
            {
                fields.AddRange([($"{q}.Unit", "s"), ($"{q}.Value", seconds)]);
            }

            if (rounds.Length > 0)
            {
                fields.Add(($"Parts[0].BlockOf[{i}]", i < 4 ? "0" : "1"));
            }
        }

        return [.. fields];
    }

    private const string LoadedBlocks = "3: db row 12 22.5kg, plank 10kg 45s, db row 2×12.5kg 30s, push-up 5kg 40s | 2: row erg 60s";

    [Fact]
    public async Task A_line_in_time_keeps_its_load_on_the_card_the_page_and_the_edit_form()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", await LoadedTimes("3", "2"));

        Assert.Equal(LoadedBlocks.Replace("2×12.5kg", "12.5kg", StringComparison.Ordinal), await Stored());
        Assert.Equal(["12.5"], (await Parts()).Single().Movements.SelectMany(m => m.Quantities).Where(q => q.Pair).Select(q => q.Value.ToString("0.##", CultureInfo.InvariantCulture)));
        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal(["3 rounds", "12 DB Row – 22,5 kg", "Plank – 45 s · 10 kg", "DB Row – 30 s · 2×12,5 kg", "Push-up – 40 s · 5 kg", "Puis 2 rounds", "Row erg – 60 s"], Said(page.QuerySelector("main")!));
        Assert.Equal(["3 × 12", "3 × 45 s · 10 kg", "3 × 30 s · 2×12,5 kg", "3 × 40 s · 5 kg", "2 × 60 s"], await Tiles(browser));

        // The form shows the load as the quantity of the line and the time beside it, and gives the same rows back.
        var path = Html.EditPath(card);
        var edit = await (await browser.Get(path)).ReadHtml();
        Assert.Equal(["45", "30", "40"], edit.QuerySelectorAll("#partie-1 input[data-f=xvalue]").Select(i => i.GetAttribute("value")));
        Assert.Equal(["s", "s", "s"], edit.QuerySelectorAll("#partie-1 input[data-f=xunit]").Select(i => i.GetAttribute("value")));
        var before = await Stored();
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, path, Fields(edit))).StatusCode);
        Assert.Equal(before, await Stored());
        Assert.Equal(["12.5"], (await Parts()).Single().Movements.SelectMany(m => m.Quantities).Where(q => q.Pair).Select(q => q.Value.ToString("0.##", CultureInfo.InvariantCulture)));

        // A corrected load and a corrected time are saved, each without touching the other.
        var again = await (await browser.Get(path)).ReadHtml();
        (string, string)[] Changed() => [.. Fields(again).Select(f => f.Item1 switch
        {
            "Parts[0].Qty[1].Value" => (f.Item1, "15"),
            "Parts[0].Qty[2].ExtraValue" => (f.Item1, "50"),
            _ => f,
        })];
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, path, Changed())).StatusCode);
        Assert.Equal(LoadedBlocks.Replace("2×12.5kg 30s", "12.5kg 50s", StringComparison.Ordinal).Replace("10kg 45s", "15kg 45s", StringComparison.Ordinal), await Stored());

        // A line that carries a time and a load is refused when the time is wrong, and names it.
        var refused = await (await Post(browser, path, [.. Fields(again).Select(f => f.Item1 == "Parts[0].Qty[1].ExtraValue" ? (f.Item1, "x") : f)])).ReadHtml();
        Assert.Equal("true", refused.QuerySelector("#p1-mv2-q2-value")!.GetAttribute("aria-invalid"));
        Assert.Equal("x", refused.QuerySelector("#p1-mv2-q2-value")!.GetAttribute("value"));
        Assert.Contains("15kg 45s", await Stored(), StringComparison.Ordinal);

        // A copy brings both, as corrected.
        var copy = await (await browser.Get($"/sessions/new?from={Html.SessionId(card)}")).ReadHtml();
        Assert.Equal(["45", "50", "40"], copy.QuerySelectorAll("#partie-1 input[data-f=xvalue]").Select(i => i.GetAttribute("value")));
    }

    [Fact]
    public async Task A_line_in_time_with_a_load_is_run_by_its_time_with_the_load_shown()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, Soon(), await LoadedTimes());
        var run = await (await browser.Get(RunOf(card))).ReadHtml();
        var steps = run.QuerySelectorAll("[data-step]").ToList();
        // One round: a set of reps, then the three held for a time, timed by their seconds, then the rower.
        Assert.Equal(5, steps.Count);
        Assert.Equal(["set", "timed", "timed", "timed", "timed"], steps.Select(s => s.GetAttribute("data-kind")));
        Assert.Equal(["", "45", "30", "40", "60"], steps.Select(s => s.GetAttribute("data-seconds") ?? ""));
        Assert.Equal(["", "", "true", "", ""], steps.Select(s => s.GetAttribute("data-pair") ?? ""));
        Assert.Equal(["22.5", "10", "12.5", "5", ""], steps.Select(s => s.GetAttribute("data-load") ?? ""));
    }

    private static IEnumerable<string?> Rounds(IHtmlDocument form) => form.QuerySelectorAll("#session-form [data-blocks] input").Select(i => i.GetAttribute("value"));

    // The headings and the lines, in the order of the page.
    private static string[] Said(AngleSharp.Dom.IElement root) =>
        [.. root.QuerySelectorAll("h3.label, h3.part-label, .movement-lines .line-body, .movement-lines .wod-line").Select(t => t.TextContent.Replace('\u00a0', ' ').Trim())];

    private static async Task<string[]> Tiles(HttpClient browser) =>
        [.. (await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("li.session-fold .tile .tile-scheme").Select(t => t.TextContent.Replace('\u00a0', ' '))];

    private static string RunOf(string card) => $"/sessions/{Html.SessionId(card)}/run";

    private string Soon() => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow().AddMinutes(1), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    private static async Task<HttpResponseMessage> Post(HttpClient browser, string path, params (string, string)[] fields) =>
        await browser.Post(path, await browser.AntiforgeryToken(path), fields);

    private static async Task<string> Save(HttpClient browser, string date, (string, string)[] fields)
    {
        var saved = await Post(browser, "/sessions/new/steps", [("Date", date), ("Steps", "{}"), .. fields]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        return saved.Headers.Location!.OriginalString;
    }

    // As « WOD libre » posts them: each line in reps with its load, or in time as one quantity in seconds; the rounds of
    // each block; without any, as the session form does.
    private async Task<(string, string)[]> Lines(params string[] rounds) => await TimesLines("1", rounds);

    private async Task<(string, string)[]> TimesLines(string times, params string[] rounds)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var movements = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements;
        var fields = new List<(string, string)> { ("Parts[0].Type", "accessory"), ("Parts[0].Times", times) };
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

    private async Task<List<SessionPart>> Parts()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Set<SessionPart>().IgnoreQueryFilters()
            .Include(p => p.Movements).ThenInclude(m => m.Quantities).Include(p => p.Movements).ThenInclude(m => m.Movement).ToListAsync(TestContext.Current.CancellationToken);
    }

    // "3: db row 12 22.5kg, plank 45s | 2: …": each line with its sets, a set as its reps then its quantities.
    private static string Describe(SessionPart part) => string.Join(" | ", part.Blocks().Select(b => $"{b.Rounds}: {string.Join(", ", b.Lines.Select(l => $"{l[0].Movement!.NameKey} {string.Join(" + ", l.Select(Set))}"))}"));

    private static string Set(PartMovement set) => string.Join(" ", new[] { set.Reps?.ToString(CultureInfo.InvariantCulture) }.Concat(set.OrderedQuantities().Select(q => q.Value.ToString("0.##", CultureInfo.InvariantCulture) + Quantity.Code(q.Unit))).Where(t => t is not null));

    private async Task<string> Stored() => Describe(Assert.IsType<AccessoryPart>(Assert.Single(await Parts())));

    private async Task<string[]> StoredAll() => [.. (await Parts()).OrderBy(p => p.SessionId).Select(Describe)];

    private async Task<string> StoredTimes()
    {
        var part = Assert.Single(await Parts());
        return $"{part.Times} / {(part.BlockRounds is null ? "null" : string.Join(",", part.BlockRounds))} / {part.Blocks().Count}";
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
