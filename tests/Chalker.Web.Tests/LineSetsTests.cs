using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #138: each set of a movement line has its own reps and quantity.
public class LineSetsTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static readonly (string, string)[] Amrap = [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5")];

    [Fact]
    public async Task Sets_of_different_reps_and_loads_are_saved_shown_and_edited()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await Save(browser, [.. Amrap,
            ("Parts[0].Movements[0]", await Id("burpee")), ("Parts[0].Reps[0]", "5"),
            ("Parts[0].Movements[1]", await Id("wall ball")), ("Parts[0].Reps[1]", "10"),
            ("Parts[0].Qty[0].Line", "1"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "6"),
            ("Parts[0].MoreSets[0].Line", "0"), ("Parts[0].MoreSets[0].Reps", "4"),
            ("Parts[0].MoreSets[1].Line", "0"), ("Parts[0].MoreSets[1].Reps", "3"),
            ("Parts[0].MoreSets[2].Line", "1"), ("Parts[0].MoreSets[2].Reps", "10"), ("Parts[0].MoreSets[2].Unit", "kg"), ("Parts[0].MoreSets[2].Value", "6"),
            ("Parts[0].MoreSets[3].Line", "1"), ("Parts[0].MoreSets[3].Reps", "8"), ("Parts[0].MoreSets[3].Unit", "kg"), ("Parts[0].MoreSets[3].Value", "9")]);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var detail = saved.Headers.Location!.OriginalString;
        Assert.Equal(["5 · 4 · 3 Burpee", "Wall ball : 2 × 10 – 6 kg · 8 – 9 kg"], (await Page(browser, detail)).QuerySelectorAll("main .movement-lines > li:not(.wod-line)").Select(l => l.TextContent));
        Assert.Contains("5 · 4 · 3 Burpee", (await Page(browser, "/sessions")).QuerySelector("main")!.TextContent, StringComparison.Ordinal);

        var edit = await Page(browser, Html.EditPath(detail));
        Assert.Equal(["5", "4", "3", "10", "10", "8"], Reps(edit));
        var again = await Save(browser, Fields(edit), Html.EditPath(detail));
        Assert.Equal(HttpStatusCode.Redirect, again.StatusCode);
        Assert.Equal(["5 · 4 · 3 Burpee", "Wall ball : 2 × 10 – 6 kg · 8 – 9 kg"], (await Page(browser, detail)).QuerySelectorAll("main .movement-lines > li:not(.wod-line)").Select(l => l.TextContent));
    }

    [Fact]
    public async Task A_set_added_copies_the_last_one_and_any_set_but_the_only_one_can_be_removed()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var one = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Movements[0]", await Id("burpee")), ("Parts[0].Reps[0]", "5"), ("Action", "mv-addset-1-1")]);
        Assert.Equal(["5", "5"], Reps(one));
        Assert.Equal(["1", "2"], one.QuerySelectorAll("#p1-mv .set-no").Select(n => n.TextContent));

        var typed = Fields(one).Select(f => f.Item1 == "Parts[0].MoreSets[0].Reps" ? (f.Item1, "3") : f).ToArray();
        var removed = await Post(browser, [.. typed, ("Action", "mv-rmset-1-1-1")]);

        Assert.Equal(["3"], Reps(removed));
        Assert.True(removed.QuerySelector("#p1-mv button[value='mv-rmset-1-1-1']")!.HasAttribute("disabled"));
    }

    [Fact]
    public async Task Moving_or_removing_a_line_takes_its_sets_with_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        (string, string)[] lines = [("Parts[0].Type", "amrap"),
            ("Parts[0].Movements[0]", await Id("burpee")), ("Parts[0].Reps[0]", "5"),
            ("Parts[0].Movements[1]", await Id("wall ball")), ("Parts[0].Reps[1]", "10"),
            ("Parts[0].MoreSets[0].Line", "0"), ("Parts[0].MoreSets[0].Reps", "4")];

        Assert.Equal(["10", "5", "4"], Reps(await Post(browser, [.. lines, ("Action", "mv-down-1-1")])));
        Assert.Equal(["10"], Reps(await Post(browser, [.. lines, ("Action", "mv-remove-1-1")])));
    }

    [Fact]
    public async Task Each_set_has_its_own_unit()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await Save(browser, [.. Amrap, ("Parts[0].Movements[0]", await Id("burpee")), ("Parts[0].Reps[0]", ""),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "m"), ("Parts[0].Qty[0].Value", "400"),
            ("Parts[0].MoreSets[0].Line", "0"), ("Parts[0].MoreSets[0].Unit", "cal"), ("Parts[0].MoreSets[0].Value", "15")]);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var detail = saved.Headers.Location!.OriginalString;
        var edit = await Page(browser, Html.EditPath(detail));
        Assert.Equal("m", ((IHtmlSelectElement)edit.QuerySelector("#p1-mv1-q1-unit")!).Value);
        Assert.Equal("cal", ((IHtmlSelectElement)edit.QuerySelector("#p1-mv1-s2-q1-unit")!).Value);

        Assert.Equal(HttpStatusCode.Redirect, (await Save(browser, Fields(edit), Html.EditPath(detail))).StatusCode);
        Assert.Equal("Burpee : 400 m · 15 cal", (await Page(browser, detail)).QuerySelector("main .movement-lines > li:not(.wod-line)")!.TextContent);
    }

    [Fact]
    public async Task A_value_without_a_unit_is_refused_on_its_own_set()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var refused = await Post(browser, [.. Amrap, ("Parts[0].Movements[0]", await Id("burpee")), ("Parts[0].Reps[0]", ""),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "m"), ("Parts[0].Qty[0].Value", "400"),
            ("Parts[0].MoreSets[0].Line", "0"), ("Parts[0].MoreSets[0].Value", "15")]);

        Assert.NotNull(refused.QuerySelector("#p1-mv1-s2-q1-unit-err"));
        Assert.Null(refused.QuerySelector("#p1-mv1-q1-unit-err"));
    }

    [Theory]
    [InlineData("s", "45", "30")]
    [InlineData("min", "1,5", "1")]
    public async Task A_quantity_can_be_a_time(string unit, string first, string second)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await Save(browser, [.. Amrap, ("Parts[0].Movements[0]", await Id("burpee")), ("Parts[0].Reps[0]", ""),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", unit), ("Parts[0].Qty[0].Value", first),
            ("Parts[0].MoreSets[0].Line", "0"), ("Parts[0].MoreSets[0].Unit", unit), ("Parts[0].MoreSets[0].Value", second)]);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var line = (await Page(browser, saved.Headers.Location!.OriginalString)).QuerySelector("main .movement-lines > li:not(.wod-line)")!;
        Assert.Equal($"Burpee : {first} {unit} · {second} {unit}", line.TextContent);
    }

    [Theory]
    [InlineData("plank")]
    [InlineData("overhead hold")]
    public async Task A_hold_starts_in_seconds_with_no_reps(string hold)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "accessory"), ("Parts[0].Movements[0]", await Id(hold)), ("Action", "mv-addset-1-1")]);

        Assert.Empty(Reps(page));
        Assert.Equal("s", ((IHtmlSelectElement)page.QuerySelector("#p1-mv1-q1-unit")!).Value);
        // #173: the sets share the unit, chosen once.
        Assert.Null(page.QuerySelector("#p1-mv1-s2-q1-unit"));
        Assert.Equal(2, page.QuerySelectorAll("#p1-mv .line-sets input.input-w6").Length);
    }

    [Fact]
    public async Task A_long_session_passes_the_default_limit_of_form_values()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var burpee = await Id("burpee");
        List<(string, string)> fields = [.. Amrap];
        for (var line = 0; line < 15; line++)
        {
            fields.AddRange([($"Parts[0].Movements[{line}]", burpee), ($"Parts[0].Reps[{line}]", "5")]);
        }

        for (var set = 0; set < 15 * 19; set++)
        {
            fields.AddRange([($"Parts[0].MoreSets[{set}].Line", $"{set / 19}"), ($"Parts[0].MoreSets[{set}].Reps", "5"), ($"Parts[0].MoreSets[{set}].Value", ""), ($"Parts[0].MoreSets[{set}].Original", "")]);
        }

        var saved = await Save(browser, [.. fields]);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal("20 × 5 Burpee", (await Page(browser, saved.Headers.Location!.OriginalString)).QuerySelector("main .movement-lines > li:not(.wod-line)")!.TextContent);
    }

    // #173: a line is folded to a summary of its sets.
    [Theory]
    [InlineData("12", "25", "25", "2 × 12 · 25 kg")]
    [InlineData("8", "40", "50,5", "12-8 · 40 à 50,5 kg")]
    public async Task A_line_is_folded_to_a_summary_of_its_sets(string secondReps, string first, string second, string summary)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await Save(browser, [.. Amrap, ("Parts[0].Movements[0]", await Id("clean")), ("Parts[0].Reps[0]", "12"),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", first),
            ("Parts[0].MoreSets[0].Line", "0"), ("Parts[0].MoreSets[0].Reps", secondReps), ("Parts[0].MoreSets[0].Unit", "kg"), ("Parts[0].MoreSets[0].Value", second)]);

        var edit = await Page(browser, Html.EditPath(saved.Headers.Location!.OriginalString));

        Assert.Equal(summary, edit.QuerySelector("#p1-mv [data-summary]")!.TextContent);
        Assert.False(edit.QuerySelector("#p1-mv .mv-fold")!.HasAttribute("open"));
    }

    [Fact]
    public async Task The_unit_chosen_once_for_a_line_applies_to_all_its_sets()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var added = await Post(browser, [.. Amrap, ("Parts[0].Movements[0]", await Id("burpee")), ("Parts[0].Reps[0]", ""),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "m"), ("Parts[0].Qty[0].Value", "400"), ("Action", "mv-addset-1-1")]);
        var changed = Fields(added).Select(f => f.Item1 == "Parts[0].Qty[0].Unit" ? (f.Item1, "cal") : f).ToArray();

        var saved = await Save(browser, changed);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal("2 × Burpee – 400 cal", (await Page(browser, saved.Headers.Location!.OriginalString)).QuerySelector("main .movement-lines > li:not(.wod-line)")!.TextContent);
    }

    [Fact]
    public async Task A_line_stays_unfolded_across_a_round_trip()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        (string, string)[] lines = [("Parts[0].Type", "amrap"),
            ("Parts[0].Movements[0]", await Id("burpee")), ("Parts[0].Reps[0]", "5"),
            ("Parts[0].Movements[1]", await Id("pull-up")), ("Parts[0].Reps[1]", "10")];

        Assert.Equal([false, true], Open(await Post(browser, [.. lines, ("Action", "mv-addset-1-2")])));
        Assert.Equal([true, false], Open(await Post(browser, [.. lines, ("Parts[0].Open[0]", "false"), ("Parts[0].Open[1]", "true"), ("Action", "mv-up-1-2")])));
    }

    [Fact]
    public async Task A_line_with_an_error_is_unfolded()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var refused = await Post(browser, [.. Amrap,
            ("Parts[0].Movements[0]", await Id("burpee")), ("Parts[0].Reps[0]", "5"),
            ("Parts[0].Movements[1]", await Id("pull-up")), ("Parts[0].Reps[1]", "x")]);

        Assert.Equal([false, true], Open(refused));
    }

    private static IEnumerable<bool> Open(IHtmlDocument page) => page.QuerySelectorAll("#p1-mv .mv-fold").Select(f => f.HasAttribute("open"));

    private static IEnumerable<string?> Reps(IHtmlDocument page) =>
        page.QuerySelectorAll("#p1-mv .line-reps input").Select(i => i.GetAttribute("value"));

    /// <summary>The fields a browser would post from the page.</summary>
    private static (string, string)[] Fields(IHtmlDocument page) =>
        [.. page.QuerySelectorAll("#session-form input[name], #session-form textarea[name], #session-form select[name]")
            .Where(e => e.GetAttribute("name") is not ("__RequestVerificationToken" or "Date")
                && e is not IHtmlInputElement { Type: "radio" or "checkbox", IsChecked: false })
            .Select(e => (e.GetAttribute("name")!, e switch
            {
                IHtmlInputElement input => input.Value,
                IHtmlTextAreaElement area => area.Value,
                _ => ((IHtmlSelectElement)e).Value!,
            }))];

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path) => await (await browser.Get(path)).ReadHtml();

    private static async Task<IHtmlDocument> Post(HttpClient browser, (string, string)[] fields) => await (await Save(browser, fields)).ReadHtml();

    private static async Task<HttpResponseMessage> Save(HttpClient browser, (string, string)[] fields, string path = "/sessions/new")
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await browser.Post(path, token, [("Date", "2026-12-03"), .. fields]);
    }

    private async Task<string> Id(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken)).ToString();
    }
}
