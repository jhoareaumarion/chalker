using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #476: a seeded movement that takes no unit shows neither the unit nor the value.
public class NoUnitMovementTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static readonly (string, string)[] Amrap = [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5")];

    [Fact]
    public async Task A_line_of_a_movement_with_no_unit_has_no_unit_nor_value_on_any_set()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [.. Amrap, ("Parts[0].Movements[0]", await Id("burpee")), ("Parts[0].Reps[0]", "5"),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].MoreSets[0].Line", "0"), ("Parts[0].MoreSets[0].Reps", "4"), ("Action", "show")]);

        var line = page.QuerySelector("#p1-mv > ol > li")!;
        Assert.Null(line.QuerySelector(".mv-unit"));
        Assert.Null(line.QuerySelector("select"));
        Assert.Empty(line.QuerySelectorAll("input[name$='.Unit'], input[name$='.Value'], input[name$='.Original']"));
        Assert.Empty(line.QuerySelectorAll(".set-value, .set-values, .set-extra select, .set-head .set-value"));
        // The sets and reps stay.
        Assert.Equal(["5", "4"], line.QuerySelectorAll(".line-reps input").Select(i => i.GetAttribute("value")));
        // The second set still names its line, so the quantities of the next lines stay in step.
        Assert.Equal("0", line.QuerySelector("input[name='Parts[0].MoreSets[0].Line']")!.GetAttribute("value"));
    }

    [Fact]
    public async Task The_sample_of_a_no_unit_line_the_script_copies_has_no_fields_and_an_added_movement_keeps_them()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var samples = (await (await browser.Get("/sessions/new")).ReadHtml()).QuerySelectorAll("template[data-line-template]").SelectMany(t => ((IHtmlTemplateElement)t).Content.QuerySelectorAll("li.mv-item")).ToList();

        Assert.NotEmpty(samples);
        var noUnit = samples.Where(s => s.QuerySelector(".mv-unit, select") is null && s.QuerySelector("[data-rest]") is null).ToList();
        Assert.NotEmpty(noUnit);
        // Another kind of line has the fields: an added movement, with no known unit.
        Assert.Contains(samples, s => s.QuerySelector(".mv-unit select[data-unit]") is not null);
    }

    [Fact]
    public async Task A_movement_an_athlete_added_keeps_the_unit_and_the_value()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Picking", "true"), ("Parts[0].NewName", "Sandbag carry"), ("Action", "mv-new-1")]);

        var page = await Post(browser, [.. Amrap, ("Parts[0].Movements[0]", await Id("sandbag carry")), ("Parts[0].Reps[0]", "5"), ("Parts[0].Qty[0].Line", "0"), ("Action", "show")]);

        Assert.NotNull(page.QuerySelector("#p1-mv1-q1-unit"));
        Assert.NotNull(page.QuerySelector("#p1-mv1-q1-value"));
    }

    [Fact]
    public async Task Replacing_a_movement_with_one_that_takes_no_unit_drops_the_units_and_values()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (thruster, burpee) = (await Id("thruster"), await Id("burpee"));

        var page = await Post(browser, [.. Amrap, ("Parts[0].Movements[0]", thruster), ("Parts[0].Reps[0]", "21"),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "43"),
            ("Parts[0].MoreSets[0].Line", "0"), ("Parts[0].MoreSets[0].Reps", "15"), ("Parts[0].MoreSets[0].Unit", "kg"), ("Parts[0].MoreSets[0].Value", "60"),
            ("Parts[0].Replacing", "0"), ("Action", $"mv-swap-1-{burpee}")]);

        Assert.Equal(["Burpee"], page.QuerySelectorAll("#p1-mv > ol .mv-head .row-title").Select(t => t.TextContent));
        Assert.Empty(page.QuerySelectorAll("#p1-mv .line-sets input[name$='.Unit'], #p1-mv .line-sets input[name$='.Value'], #p1-mv select"));
        Assert.Equal(["21", "15"], page.QuerySelectorAll("#p1-mv .line-reps input").Select(i => i.GetAttribute("value")));
    }

    [Fact]
    public async Task Replacing_a_no_unit_movement_with_one_that_has_a_unit_shows_the_fields_with_its_unit_and_default()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (burpee, row) = (await Id("burpee"), await Id("row erg"));

        var page = await Post(browser, [.. Amrap, ("Parts[0].Movements[0]", burpee), ("Parts[0].Reps[0]", "5"), ("Parts[0].Qty[0].Line", "0"),
            ("Parts[0].Replacing", "0"), ("Action", $"mv-swap-1-{row}")]);

        Assert.Equal("cal", ((IHtmlSelectElement)page.QuerySelector("#p1-mv1-q1-unit")!).Value);
        Assert.Equal("10", page.QuerySelector("#p1-mv1-q1-value")!.GetAttribute("value"));
        Assert.NotNull(page.QuerySelector("#p1-mv1-q1-value"));
    }

    [Fact]
    public async Task A_line_with_a_value_saved_before_shows_it_until_the_session_is_saved_then_loses_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        // Saved as a movement of an athlete, which keeps its fields, then turned into Pull-up as if saved before this change.
        await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Picking", "true"), ("Parts[0].NewName", "Sandbag carry"), ("Action", "mv-new-1")]);
        var saved = await Save(browser, [.. Amrap, ("Parts[0].Movements[0]", await Id("sandbag carry")), ("Parts[0].Reps[0]", "5"),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "10")]);
        var detail = saved.Headers.Location!.OriginalString;
        var pullUp = await Id("pull-up");
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            var guid = Guid.Parse(pullUp);
            Assert.Equal(1, await db.PartMovements.IgnoreQueryFilters().ExecuteUpdateAsync(s => s.SetProperty(m => m.MovementId, guid), TestContext.Current.CancellationToken));
        }

        Assert.Contains("10 kg", (await Page(browser, detail)).QuerySelector("main .movement-lines > li:not(.wod-line)")!.TextContent, StringComparison.Ordinal);
        var edit = await Page(browser, Html.EditPath(detail));
        Assert.Equal("10", edit.QuerySelector("#p1-mv1-q1-value")!.GetAttribute("value"));
        Assert.Equal("kg", ((IHtmlSelectElement)edit.QuerySelector("#p1-mv1-q1-unit")!).Value);

        Assert.Equal(HttpStatusCode.Redirect, (await Save(browser, Fields(edit), Html.EditPath(detail))).StatusCode);

        var after = (await Page(browser, detail)).QuerySelector("main .movement-lines > li:not(.wod-line)")!.TextContent;
        Assert.DoesNotContain("kg", after, StringComparison.Ordinal);
        Assert.Contains("Pull-up", after, StringComparison.Ordinal);
        Assert.Null((await Page(browser, Html.EditPath(detail))).QuerySelector("#p1-mv1-q1-value"));
    }

    [Fact]
    public async Task A_unit_and_value_posted_for_a_no_unit_line_are_ignored()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await Save(browser, [.. Amrap, ("Parts[0].Movements[0]", await Id("pull-up")), ("Parts[0].Reps[0]", "5"),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "10"),
            ("Parts[0].MoreSets[0].Line", "0"), ("Parts[0].MoreSets[0].Reps", "4"), ("Parts[0].MoreSets[0].Unit", "kg"), ("Parts[0].MoreSets[0].Value", "12")]);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var line = (await Page(browser, saved.Headers.Location!.OriginalString)).QuerySelector("main .movement-lines > li:not(.wod-line)")!.TextContent;
        Assert.Equal("5 · 4 Pull-up", line);
    }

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
