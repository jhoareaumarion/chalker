using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #521: an AMRAP's last round, entered movement by movement; the extra reps are its sum.
public class AmrapLastRoundTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_page_carries_the_figure_of_a_movement_no_line_uses_yet_for_a_line_added_in_the_browser()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Post(browser, [("Parts[0].Description", "Fran"), ("Action", "show")])).ReadHtml();

        Assert.NotNull(page.QuerySelector("#session-form [data-figure-defs] symbol#fig-wall-ball"));
    }

    [Fact]
    public async Task Every_line_that_counts_gets_a_tile_out_of_its_count_in_its_unit_and_a_rest_gets_none()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Post(browser, [.. await Round("400", "10", "3"), ("Action", "show")])).ReadHtml();

        var tiles = page.QuerySelectorAll("#partie-1 [data-tiles] > li.tile-input");
        Assert.Equal(["Run", "Pull-up", "Rest", "Burpee"], tiles.Select(t => t.QuerySelector(".tile-name")!.TextContent));
        Assert.Equal([false, false, true, false], tiles.Select(t => t.HasAttribute("hidden")));
        Assert.Equal(["/ 400 m", "/ 10", "/ 0", "/ 8"], tiles.Select(t => t.QuerySelector(".tile-entry .unit")!.TextContent));
        var input = page.QuerySelector("input#p1-lr1")!;
        Assert.Equal(("Parts[0].LastRound[0]", "400", "numeric", "5", "p1-lr1-of"), (input.GetAttribute("name"), input.GetAttribute("value"), input.GetAttribute("inputmode"), input.GetAttribute("maxlength"), input.GetAttribute("aria-describedby")));
        Assert.Equal("Run", page.QuerySelector("label[for=p1-lr1]")!.TextContent);
        Assert.Equal("#fig-run", tiles[0].QuerySelector("svg.lift-picto use")!.GetAttribute("href"));
        Assert.NotNull(page.QuerySelector("#session-form [data-figure-defs] symbol#fig-neutral"));

        // The result is one line: rounds, then the extra reps, the sum of the tiles, not typed.
        Assert.Equal("413", page.QuerySelector("#partie-1 .score-line output#p1-extra")!.TextContent);
        Assert.NotNull(page.QuerySelector("#partie-1 [data-typed-extra][hidden] input#p1-reps"));
        Assert.Equal("Tours complets", page.QuerySelector("#p1-rounds")!.GetAttribute("aria-label"));
        Assert.True(page.QuerySelector("#p1-lr-partial")!.HasAttribute("checked"));
        Assert.Equal(["Tour incomplet", "Tour complet"], page.QuerySelectorAll(".seg-round label").Select(l => l.TextContent));
        Assert.Equal("full", page.QuerySelector("#p1-lr-full")!.GetAttribute("value"));
        Assert.Equal("fit", page.QuerySelector("#partie-1 .last-round .tiles-nav")!.GetAttribute("data-tile-nav"));
    }

    [Fact]
    public async Task An_amrap_without_a_line_that_counts_keeps_a_typed_extra_reps_field()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Post(browser, [("Parts[0].Description", "Fran"), ("Action", "show")])).ReadHtml();

        Assert.NotNull(page.QuerySelector("#partie-1 [data-typed-extra]:not([hidden]) input#p1-reps"));
        Assert.NotNull(page.QuerySelector("#partie-1 [data-last-round][hidden]"));
        Assert.NotNull(page.QuerySelector("#partie-1 output#p1-extra[hidden]"));
    }

    [Fact]
    public async Task An_unfinished_round_saves_each_tile_and_their_sum_as_the_extra_reps()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await Post(browser, [.. await Round("400", "10", "3"), ("Parts[0].LastRoundState", "partial"), ("Parts[0].ExtraReps", "999")]);

        var detail = await Follow(browser, saved);
        Assert.Equal("5t + 413", detail.QuerySelector("main .score-hero .num")!.TextContent);
        Assert.Equal("413 {400,10,0,3}", await Stored());
        var edit = await (await browser.Get(Html.EditPath(saved.Headers.Location!.OriginalString))).ReadHtml();
        Assert.Equal(["400", "10", "0", "3"], edit.QuerySelectorAll("[name^='Parts[0].LastRound[']").Select(t => t.GetAttribute("value")));
        Assert.True(edit.QuerySelector("#p1-lr-partial")!.HasAttribute("checked"));
        Assert.Equal("413", edit.QuerySelector("#p1-extra")!.TextContent);
    }

    [Fact]
    public async Task A_complete_round_saves_no_last_round_and_0_extra_reps()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await Post(browser, [.. await Round("400", "99", "x"), ("Parts[0].LastRoundState", "full")]);

        var detail = await Follow(browser, saved);
        Assert.Equal("5t", detail.QuerySelector("main .score-hero .num")!.TextContent);
        Assert.Equal("0 null", await Stored());
        var edit = await (await browser.Get(Html.EditPath(saved.Headers.Location!.OriginalString))).ReadHtml();
        Assert.True(edit.QuerySelector("#p1-lr-full")!.HasAttribute("checked"));
        Assert.Equal("0", edit.QuerySelector("#p1-extra")!.TextContent);
    }

    [Fact]
    public async Task A_tile_above_its_line_is_refused_on_that_tile()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await Post(browser, [.. await Round("400", "11", "3"), ("Parts[0].LastRoundState", "partial")])).ReadHtml();

        Assert.Equal(["#p1-lr2"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Partie 1 : Le dernier tour ne dépasse pas ce que compte chaque mouvement en un tour.", page.QuerySelector(".error-summary a")!.TextContent);
        Assert.Equal("Pull-up : un nombre entier de 0 à 10.", page.QuerySelector("#p1-lr2-err")!.TextContent);
        var input = page.QuerySelector("#p1-lr2")!;
        Assert.Equal(("11", "true", "p1-lr2-of p1-lr2-err"), (input.GetAttribute("value"), input.GetAttribute("aria-invalid"), input.GetAttribute("aria-describedby")));
        Assert.Equal(0, await Count());
    }

    // ADR 0025: a page or an outbox entry from before the tiles posts no bar and keeps the extra reps typed.
    [Fact]
    public async Task A_post_without_the_bar_keeps_its_typed_extra_reps()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await Post(browser, [.. await Round(null, null, null), ("Parts[0].ExtraReps", "12")]);

        Assert.Equal("5t + 12", (await Follow(browser, saved)).QuerySelector("main .score-hero .num")!.TextContent);
        Assert.Equal("12 null", await Stored());
    }

    // ADR 0053: extra reps saved as one total, as before the tiles or in the steps of « WOD libre », stay one.
    [Fact]
    public async Task Extra_reps_saved_as_a_total_are_edited_as_a_total_under_a_round()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await Post(browser, [.. await Round(null, null, null), ("Parts[0].ExtraReps", "405"), ("Parts[0].LastRoundState", "total")]);

        var edit = await (await browser.Get(Html.EditPath(saved.Headers.Location!.OriginalString))).ReadHtml();

        Assert.All(edit.QuerySelectorAll("[name^='Parts[0].LastRound[']"), t => Assert.Null(t.GetAttribute("value")));
        Assert.True(edit.QuerySelector("#p1-lr-total")!.HasAttribute("checked"));
        Assert.Equal("405", edit.QuerySelector("[data-typed-extra]:not([hidden]) #p1-reps")!.GetAttribute("value"));

        var refused = await (await Post(browser, [.. await Round(null, null, null), ("Parts[0].ExtraReps", "418"), ("Parts[0].LastRoundState", "total")])).ReadHtml();
        Assert.Equal("Les reps du tour incomplet restent en dessous d’un tour entier.", refused.QuerySelector("#p1-reps-err")!.TextContent.Trim());
    }

    [Fact]
    public async Task Doing_it_again_another_day_does_not_copy_the_last_round()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await Post(browser, [.. await Round("400", "10", "3"), ("Parts[0].LastRoundState", "partial")]);

        var copy = await (await browser.Get($"/sessions/new?from={Html.SessionId(saved.Headers.Location!.OriginalString)}")).ReadHtml();

        Assert.Equal([null, null, null, null], copy.QuerySelectorAll("[name^='Parts[0].LastRound[']").Select(t => t.GetAttribute("value")));
        Assert.True(copy.QuerySelector("#p1-lr-partial")!.HasAttribute("checked"));
        Assert.Equal(("0", "0"), (copy.QuerySelector("#p1-rounds")!.GetAttribute("value"), copy.QuerySelector("#p1-extra")!.TextContent));
    }

    // #684: one set of each movement is one round; the rounds are computed, a tile takes one set.
    [Fact]
    public async Task The_rounds_are_the_sets_of_the_lines_and_a_tile_counts_one_set()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        (string, string)[] lines =
        [
            ("Parts[0].Rounds", "9"), ("Parts[0].ExtraReps", "0"),
            ("Parts[0].Movements[0]", await Id("pull-up")), ("Parts[0].Reps[0]", "10"),
            ("Parts[0].MoreSets[0].Line", "0"), ("Parts[0].MoreSets[0].Reps", "10"),
            ("Parts[0].MoreSets[1].Line", "0"), ("Parts[0].MoreSets[1].Reps", "10"),
            ("Parts[0].Movements[1]", await Id("burpee")), ("Parts[0].Reps[1]", "8"),
            ("Parts[0].MoreSets[2].Line", "1"), ("Parts[0].MoreSets[2].Reps", "8"),
        ];

        var page = await (await Post(browser, [.. lines, ("Action", "show")])).ReadHtml();

        Assert.Equal("2", page.QuerySelector("#partie-1 output[data-rounds]:not([hidden])")!.TextContent);
        Assert.NotNull(page.QuerySelector("#partie-1 [data-typed-rounds][hidden] input#p1-rounds"));
        Assert.Equal(["/ 10", "/ 8"], page.QuerySelectorAll("#partie-1 [data-tiles] .tile-entry .unit").Select(u => u.TextContent));

        var saved = await Post(browser, [.. lines, ("Parts[0].LastRoundState", "partial"), ("Parts[0].LastRound[0]", "10"), ("Parts[0].LastRound[1]", "3")]);

        Assert.Equal("2t + 13", (await Follow(browser, saved)).QuerySelector("main .score-hero .num")!.TextContent);
        Assert.Equal("13 {10,3}", await Stored());
    }

    // The mockup's round: Run 400 m, Pull-up 10, a rest, Burpee 8; the tiles as typed, none when null.
    private async Task<(string, string)[]> Round(string? run, string? pullUps, string? burpees) =>
    [
        ("Parts[0].Rounds", "5"),
        ("Parts[0].Movements[0]", await Id("run")), ("Parts[0].Reps[0]", ""), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "m"), ("Parts[0].Qty[0].Value", "400"),
        ("Parts[0].Movements[1]", await Id("pull-up")), ("Parts[0].Reps[1]", "10"),
        ("Parts[0].Movements[2]", await Id("rest")), ("Parts[0].Reps[2]", "1:00"),
        ("Parts[0].Movements[3]", await Id("burpee")), ("Parts[0].Reps[3]", "8"),
        .. run is null ? [] : new[] { ("Parts[0].LastRound[0]", run), ("Parts[0].LastRound[1]", pullUps!), ("Parts[0].LastRound[2]", "50"), ("Parts[0].LastRound[3]", burpees!) },
    ];

    private static async Task<HttpResponseMessage> Post(HttpClient browser, (string, string)[] fields)
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await browser.Post("/sessions/new", token, [("Date", "2026-12-03"), ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "20"), .. fields]);
    }

    private static async Task<IHtmlDocument> Follow(HttpClient browser, HttpResponseMessage redirect)
    {
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        return await (await browser.Get(redirect.Headers.Location!.OriginalString)).ReadHtml();
    }

    /// <summary>The extra reps and the last round of the one saved part, as stored.</summary>
    private async Task<string> Stored()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database
            .SqlQuery<string>($"select extra_reps || ' ' || coalesce(last_round_reps::text, 'null') as \"Value\" from session_parts")
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<int> Count()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM sessions").SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<string> Id(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken)).ToString();
    }
}
