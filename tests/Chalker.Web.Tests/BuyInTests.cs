using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #750, ADR 0053: the buy-in of an AMRAP is shown apart from its rounds, and the session form keeps it.
public sealed class BuyInTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_card_and_the_page_show_the_buy_in_apart_from_the_rounds()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", [.. await Lines("10"), .. Rounds]);

        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal(["Buy-in", "Un tour"], page.QuerySelectorAll("main h3.label").Select(h => h.TextContent));
        Assert.Equal([["Row erg – 15 cal"], ["10 Burpee"]], page.QuerySelectorAll("main .movement-lines").Select(l => l.QuerySelectorAll(".line-body").Select(t => t.TextContent.Trim()).ToArray()));
        Assert.Equal("5t + 4", page.QuerySelector("main .score-hero .num")!.TextContent);
        // It is no attempt of a benchmark, so it is not offered as one.
        Assert.DoesNotContain("/benchmark", page.QuerySelector("main")!.InnerHtml, StringComparison.Ordinal);

        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Equal(["Buy-in 15 cal", "10"], list.QuerySelectorAll("li.session-fold .tile-scheme").Select(t => t.TextContent.Replace('\u00a0', ' ')));
    }

    [Fact]
    public async Task A_movement_in_max_reps_says_so_and_its_score_is_a_number_of_reps()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", [.. await Lines(""), .. MaxReps]);

        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal(["Buy-in", "Ensuite"], page.QuerySelectorAll("main h3.label").Select(h => h.TextContent));
        Assert.Equal(["Row erg – 15 cal", "Burpee – max reps"], page.QuerySelectorAll("main .movement-lines .line-body").Select(t => t.TextContent.Trim()));
        Assert.Equal("87 reps", page.QuerySelector("main .score-hero .num")!.TextContent.Replace('\u00a0', ' '));
        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Equal(["Buy-in 15 cal", "Max reps"], list.QuerySelectorAll("li.session-fold .tile-scheme").Select(t => t.TextContent.Replace('\u00a0', ' ')));
    }

    [Theory]
    [InlineData("10")]
    [InlineData("")]
    public async Task The_edit_form_saves_it_back_unchanged_and_a_copy_keeps_the_buy_in(string reps)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", [.. await Lines(reps), .. reps.Length > 0 ? Rounds : MaxReps]);
        var before = await Stored();

        var edit = await (await browser.Get(Html.EditPath(card))).ReadHtml();
        Assert.Equal("Buy-in", Assert.Single(edit.QuerySelectorAll("#partie-1 .mv-item .tag")).TextContent);
        Assert.Equal([true, true], edit.QuerySelectorAll("#partie-1 [data-act='mv-up']").Select(b => b.HasAttribute("disabled")));
        Assert.Equal([true, true], edit.QuerySelectorAll("#partie-1 [data-act='mv-down']").Select(b => b.HasAttribute("disabled")));
        Assert.True(edit.QuerySelectorAll("#partie-1 [data-tiles] > li")[0].HasAttribute("hidden"));
        var saved = await browser.Post(Html.EditPath(card), await browser.AntiforgeryToken(Html.EditPath(card)), Fields(edit));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(before, await Stored());

        var copy = await (await browser.Get($"/sessions/new?from={Html.SessionId(card)}")).ReadHtml();
        Assert.Equal("0", Assert.Single(copy.QuerySelectorAll("[name='Parts[0].BuyIn']")).GetAttribute("value"));
    }

    [Fact]
    public async Task The_run_of_a_plan_shows_the_buy_in_first_and_asks_only_the_rounds()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, Soon(), await Lines("10"));

        var page = await (await browser.Get(RunOf(card))).ReadHtml();

        Assert.Equal(["Buy-in", "Un tour"], page.QuerySelectorAll("[data-wod-lines] h3").Select(h => h.TextContent.Trim()));
        Assert.Equal(["Buy-in 15 cal", "10"], page.QuerySelectorAll("[data-wod-tiles] .tile-scheme").Select(t => t.TextContent.Replace('\u00a0', ' ')));
        Assert.Equal(["Burpee"], page.QuerySelectorAll("#run-score .tile-input:not([hidden]) .tile-name").Select(t => t.TextContent));
    }

    [Fact]
    public async Task The_run_of_a_movement_in_max_reps_asks_a_number_of_reps()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var run = RunOf(await Save(browser, Soon(), await Lines("")));
        var page = await (await browser.Get(run)).ReadHtml();

        Assert.Equal("Max de reps dans le temps", page.QuerySelector("[data-step]")!.GetAttribute("data-detail"));
        Assert.Equal("hidden", page.QuerySelector("#run-score [data-rounds]")!.GetAttribute("type"));
        Assert.Equal("Sans compter le buy-in.", page.QuerySelector("#run-score .hint")!.TextContent);
        var saved = await browser.Post(run, await browser.AntiforgeryToken(run),
            ("version", page.QuerySelector("input[name=version]")!.GetAttribute("value")!), ("results[0].Step", "0"), ("scores[0].Rounds", "0"), ("scores[0].ExtraReps", "87"));

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal("0 87 : Row erg  15 True, Burpee   False", await Stored());
    }

    private static readonly (string, string)[] Rounds = [("Parts[0].Rounds", "5"), ("Parts[0].LastRoundState", "partial"), ("Parts[0].LastRound[0]", ""), ("Parts[0].LastRound[1]", "4")];

    private static readonly (string, string)[] MaxReps = [("Parts[0].Rounds", "0"), ("Parts[0].LastRoundState", "total"), ("Parts[0].ExtraReps", "87")];

    private static string RunOf(string card) => $"/sessions/{Html.SessionId(card)}/run";

    private string Soon() => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow().AddMinutes(1), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).ToString("yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture);

    private static async Task<string> Save(HttpClient browser, string date, (string, string)[] fields)
    {
        var saved = await browser.Post("/sessions/new/steps", await browser.AntiforgeryToken("/sessions/new/steps"), [("Date", date), ("Steps", "{}"), .. fields]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        return saved.Headers.Location!.OriginalString;
    }

    // As « WOD libre » posts them: a buy-in of 15 cal, then burpees.
    private async Task<(string, string)[]> Lines(string reps)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var movements = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements;
        async Task<string> Id(string key) => (await movements.SingleAsync(m => m.NameKey == key, TestContext.Current.CancellationToken)).Id.ToString();
        return
        [
            ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Times", "1"),
            ("Parts[0].BuyIn", "0"), ("Parts[0].Movements[0]", await Id("row erg")), ("Parts[0].Reps[0]", ""), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "cal"), ("Parts[0].Qty[0].Value", "15"),
            ("Parts[0].Movements[1]", await Id("burpee")), ("Parts[0].Reps[1]", reps), ("Parts[0].Qty[1].Line", "1"), ("Parts[0].Qty[1].Unit", ""), ("Parts[0].Qty[1].Value", ""),
        ];
    }

    private async Task<string> Stored()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var part = Assert.IsType<AmrapPart>(await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Set<SessionPart>().IgnoreQueryFilters()
            .Include(p => p.Movements).ThenInclude(m => m.Quantities).Include(p => p.Movements).ThenInclude(m => m.Movement).SingleAsync(TestContext.Current.CancellationToken));
        return $"{part.Rounds} {part.ExtraReps} {string.Join('-', part.LastRoundReps ?? [])}: " + string.Join(", ", part.Lines().Select(l => $"{l[0].Movement!.Name} {l[0].Reps} {string.Join('+', l[0].Quantities.Select(q => $"{q.Value:0}"))} {l[0].IsBuyIn}"));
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
