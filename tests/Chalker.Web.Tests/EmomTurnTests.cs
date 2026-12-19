using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #743, ADR 0053: an EMOM whose movements are done in turn says how long each lasts, and the session form keeps it.
public sealed class EmomTurnTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly string[] Uneven = ["1:00", "0:20", "0:40"];
    private static readonly string[] Minutes = ["1:00", "1:00", "1:00"];
    private static readonly string[] None = ["", "", ""];
    private static readonly string[] Keys = ["row erg", "burpee", "american kettlebell swing"];
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_card_and_the_page_say_the_durations_when_they_differ()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", [.. await Lines(Uneven), Score]);

        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal(["Row erg – 1:00", "Burpee – 0:20", "American kettlebell swing – 0:40 – 24 kg"], LinesOf(page));
        Assert.Equal("130 reps", page.QuerySelector("main .score-hero .num")!.TextContent.Replace('\u00a0', ' '));
        Assert.DoesNotContain("× 60 s", page.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("/benchmark", page.QuerySelector("main")!.InnerHtml, StringComparison.Ordinal);
        Assert.Equal(["1:00", "0:20", "0:40 · 24 kg"], await Tiles(browser));
    }

    [Fact]
    public async Task Movements_of_a_minute_each_show_no_duration()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", [.. await Lines(Minutes), Score]);

        Assert.Equal(["Row erg", "Burpee", "American kettlebell swing – 24 kg"], LinesOf(await (await browser.Get(card)).ReadHtml()));
        Assert.Equal(["", "", "24 kg"], await Tiles(browser));
    }

    [Fact]
    public async Task An_emom_of_before_reads_and_is_edited_as_before()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", [.. await Lines(None), Score]);

        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal(["Row erg – 15 cal", "Burpee", "American kettlebell swing – 24 kg"], LinesOf(page));
        Assert.Contains("12 × 60 s", page.QuerySelector("main")!.TextContent.Replace('\u00a0', ' '), StringComparison.Ordinal);
        Assert.Contains("/benchmark", page.QuerySelector("main")!.InnerHtml, StringComparison.Ordinal);
        Assert.Equal(["15 cal", "", "24 kg"], await Tiles(browser));
        var edit = await (await browser.Get(Html.EditPath(card))).ReadHtml();
        Assert.Empty(edit.QuerySelectorAll("[data-interval]"));
        var before = await Stored();
        await browser.Post(Html.EditPath(card), await browser.AntiforgeryToken(Html.EditPath(card)), Fields(edit));
        Assert.Equal(before, await Stored());

        var run = await (await browser.Get(RunOf(await Save(browser, Soon(), await Lines(None))))).ReadHtml();
        Assert.Equal("EMOM 12 × 1 min", run.QuerySelector("[data-step]")!.GetAttribute("data-name"));
        Assert.Equal("Chaque minute", run.QuerySelector("[data-step]")!.GetAttribute("data-detail"));
        Assert.Equal("Chaque intervalle", run.QuerySelector("[data-wod-lines] h3")!.TextContent.Trim());
    }

    [Fact]
    public async Task The_edit_form_keeps_and_corrects_the_durations_and_a_copy_has_them()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", [.. await Lines(Uneven), Score]);
        var before = await Stored();
        var path = Html.EditPath(card);

        var edit = await (await browser.Get(path)).ReadHtml();
        Assert.Equal(Uneven, edit.QuerySelectorAll("[data-interval]").Select(i => i.GetAttribute("value")));
        var saved = await browser.Post(path, await browser.AntiforgeryToken(path), Fields(edit));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(before, await Stored());
        var copy = await (await browser.Get($"/sessions/new?from={Html.SessionId(card)}")).ReadHtml();
        Assert.Equal(Uneven, copy.QuerySelectorAll("[data-interval]").Select(i => i.GetAttribute("value")));

        (string, string)[] With(string last) => [.. Fields(edit).Select(f => f.Item1 == "Parts[0].Intervals[2].Value" ? (f.Item1, last) : f)];
        var uneven = await (await browser.Post(path, await browser.AntiforgeryToken(path), With("0:30"))).ReadHtml();
        Assert.Contains("Les mouvements qui partagent une minute doivent faire 60\u00a0s en tout.", uneven.QuerySelector("#partie-1")!.TextContent, StringComparison.Ordinal);
        var wrong = await (await browser.Post(path, await browser.AntiforgeryToken(path), With("0:05"))).ReadHtml();
        Assert.Equal("true", wrong.QuerySelector("#p1-mv3-int")!.GetAttribute("aria-invalid"));
        Assert.Contains("La durée va de 0:10 à 10:00.", wrong.QuerySelector("#p1-mv3-int-err")!.TextContent, StringComparison.Ordinal);
        Assert.Equal(before, await Stored());
    }

    [Fact]
    public async Task The_run_of_a_plan_says_the_durations_and_its_score_keeps_them()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var run = RunOf(await Save(browser, Soon(), await Lines(Uneven)));
        var planned = await Stored();

        var page = await (await browser.Get(run)).ReadHtml();
        Assert.Equal("EMOM 12 min", page.QuerySelector("[data-step]")!.GetAttribute("data-name"));
        Assert.Equal("Un passage", page.QuerySelector("[data-wod-lines] h3")!.TextContent.Trim());
        Assert.Equal(["1:00", "0:20", "0:40 · 24 kg"], page.QuerySelectorAll("[data-wod-tiles] li").Select(t => t.TextContent.Replace('\u00a0', ' ')));
        Assert.Equal("", page.QuerySelector("#run-score [name='scores[0].TotalReps']")!.GetAttribute("value") ?? "");

        var saved = await browser.Post(run, await browser.AntiforgeryToken(run),
            ("version", page.QuerySelector("input[name=version]")!.GetAttribute("value")!), ("results[0].Step", "0"), ("scores[0].TotalReps", "130"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(planned.Replace("720 :", "720 130:", StringComparison.Ordinal), await Stored());
    }

    private static readonly (string, string) Score = ("Parts[0].TotalReps", "130");

    private static string[] LinesOf(IHtmlDocument page) => [.. page.QuerySelectorAll("main .movement-lines .line-body").Select(t => t.TextContent.Trim())];

    private static async Task<string[]> Tiles(HttpClient browser) =>
        [.. (await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("li.session-fold .lift-tile, li.session-fold .tile").Select(t => t.QuerySelector(".tile-scheme")?.TextContent.Replace('\u00a0', ' ') ?? "")];

    private static string RunOf(string card) => $"/sessions/{Html.SessionId(card)}/run";

    private string Soon() => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow().AddMinutes(1), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).ToString("yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture);

    private static async Task<string> Save(HttpClient browser, string date, (string, string)[] fields)
    {
        var saved = await browser.Post("/sessions/new/steps", await browser.AntiforgeryToken("/sessions/new/steps"), [("Date", date), ("Steps", "{}"), .. fields]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        return saved.Headers.Location!.OriginalString;
    }

    // As « WOD libre » posts them: an EMOM of 12 minutes, the movements with their duration and no reps. Without durations, an
    // EMOM of the session form, which gives calories to a rower.
    private async Task<(string, string)[]> Lines(string[] durations)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var movements = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements;
        var fields = new List<(string, string)> { ("Parts[0].Type", "emom"), ("Parts[0].IntervalSeconds", "60"), ("Parts[0].IntervalCount", "12"), ("Parts[0].Times", "1") };
        foreach (var (i, key) in Keys.Index())
        {
            var id = (await movements.SingleAsync(m => m.NameKey == key, TestContext.Current.CancellationToken)).Id.ToString();
            var (unit, value) = i == 2 ? ("kg", "24") : i == 0 && durations[0].Length == 0 ? ("cal", "15") : ("", "");
            fields.AddRange([($"Parts[0].Movements[{i}]", id), ($"Parts[0].Reps[{i}]", ""), ($"Parts[0].Qty[{i}].Line", $"{i}"), ($"Parts[0].Qty[{i}].Unit", unit), ($"Parts[0].Qty[{i}].Value", value)]);
            if (durations[i].Length > 0)
            {
                fields.AddRange([($"Parts[0].Intervals[{i}].Line", $"{i}"), ($"Parts[0].Intervals[{i}].Value", durations[i])]);
            }
        }

        return [.. fields];
    }

    private async Task<string> Stored()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var part = Assert.IsType<EmomPart>(await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Set<SessionPart>().IgnoreQueryFilters()
            .Include(p => p.Movements).ThenInclude(m => m.Quantities).Include(p => p.Movements).ThenInclude(m => m.Movement).SingleAsync(TestContext.Current.CancellationToken));
        return $"{part.TotalSeconds} {part.TotalReps}: " + string.Join(", ", part.Lines().Select(l => $"{l[0].Movement!.Name} {l[0].Reps} {string.Join('+', l[0].Quantities.Select(q => $"{q.Value:0}"))} {l[0].IntervalSeconds}"));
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
