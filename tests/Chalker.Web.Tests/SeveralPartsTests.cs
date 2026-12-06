using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Pages.Sessions;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #38: record several parts in one session.
public class SeveralPartsTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static List<PartForm> Parts(params string[] descriptions) => [.. descriptions.Select(d => new PartForm { Description = d })];

    [Fact]
    public void Add_puts_a_part_of_the_chosen_type_at_the_end_up_to_ten()
    {
        var parts = Parts("a");

        PartActions.Apply(parts, "add-emom");

        Assert.Equal(["free_form", "emom"], parts.Select(p => p.Type));
        var full = Parts([.. Enumerable.Range(1, 10).Select(i => $"{i}")]);
        PartActions.Apply(full, "add-amrap");
        Assert.Equal(10, full.Count);
        PartActions.Apply(parts, "add-unknown");
        Assert.Equal(2, parts.Count);
    }

    [Fact]
    public void Up_down_and_remove_rearrange_the_parts_and_do_nothing_at_the_edges()
    {
        var parts = Parts("a", "b", "c");

        PartActions.Apply(parts, "up-3");
        Assert.Equal(["a", "c", "b"], parts.Select(p => p.Description));
        PartActions.Apply(parts, "down-1");
        Assert.Equal(["c", "a", "b"], parts.Select(p => p.Description));
        PartActions.Apply(parts, "up-1");
        PartActions.Apply(parts, "down-3");
        PartActions.Apply(parts, "remove-4");
        Assert.Equal(["c", "a", "b"], parts.Select(p => p.Description));
        PartActions.Apply(parts, "remove-2");
        Assert.Equal(["c", "b"], parts.Select(p => p.Description));

        var only = Parts("x");
        PartActions.Apply(only, "remove-1");
        Assert.Single(only);
    }

    [Fact]
    public async Task Add_part_returns_the_form_with_a_new_part_at_the_end_and_keeps_what_was_typed()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "free_form"), ("Parts[0].Description", "Warm-up"), ("Action", "add-for_time")]);

        Assert.Equal(["Libre", "For Time"], page.QuerySelectorAll("section.part .part-bar .tag-type").Select(t => t.TextContent));
        Assert.Equal("Warm-up", page.QuerySelector("textarea#p1-desc")!.TextContent);
        Assert.Equal("for_time", page.QuerySelector("select#p2-type option[selected]")!.GetAttribute("value"));
        Assert.Equal("2 sur 10", page.QuerySelector("#add-h .num")!.TextContent);
        Assert.Null(page.QuerySelector(".error-summary"));
    }

    [Fact]
    public async Task The_tools_are_unavailable_where_they_cannot_act()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var single = await (await browser.Get("/sessions/new")).ReadHtml();
        Assert.Equal(3, single.QuerySelectorAll("#partie-1 .part-tools button[disabled]").Length);
        Assert.Equal(["AMRAP", "For Time", "EMOM", "Force", "Libre"], single.QuerySelectorAll(".add-grid button").Select(b => b.TextContent));

        var two = await Post(browser, [("Parts[0].Description", "a"), ("Action", "add-amrap")]);
        Assert.Equal(["up-1"], two.QuerySelectorAll("#partie-1 .part-tools button[disabled]").Select(b => b.GetAttribute("value")));
        Assert.Equal(["down-2"], two.QuerySelectorAll("#partie-2 .part-tools button[disabled]").Select(b => b.GetAttribute("value")));
        Assert.Equal("Retirer la partie 2", two.QuerySelector("#partie-2 button[value='remove-2']")!.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task At_ten_parts_add_part_is_unavailable()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var fields = Enumerable.Range(0, 10).SelectMany(i => new[] { ($"Parts[{i}].Type", "free_form"), ($"Parts[{i}].Description", $"P{i + 1}") }).ToList();

        var page = await Post(browser, [.. fields, ("Action", "add-amrap")]);

        Assert.Equal(10, page.QuerySelectorAll("section.part").Length);
        Assert.Equal(5, page.QuerySelectorAll(".add-grid button[disabled]").Length);
        Assert.Equal("10 sur 10", page.QuerySelector("#add-h .num")!.TextContent);
        Assert.Equal("Une séance a 10 parties au plus.", page.QuerySelector(".add-part .hint")!.TextContent);
    }

    [Fact]
    public async Task Moving_a_part_keeps_its_values()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "free_form"), ("Parts[0].Description", "Warm-up"), ("Parts[1].Type", "amrap"), ("Parts[1].Description", "Cindy"), ("Parts[1].DurationMin", "20"), ("Parts[1].Rounds", "18"), ("Action", "up-2")]);

        Assert.Equal(["AMRAP", "Libre"], page.QuerySelectorAll("section.part .part-bar .tag-type").Select(t => t.TextContent));
        Assert.Equal("Cindy", page.QuerySelector("textarea#p1-desc")!.TextContent);
        Assert.Equal("20", page.QuerySelector("input#p1-dur-min")!.GetAttribute("value"));
        Assert.Equal("18", page.QuerySelector("input#p1-rounds")!.GetAttribute("value"));
        Assert.Equal("Parts[0].Rounds", page.QuerySelector("input#p1-rounds")!.GetAttribute("name"));
    }

    [Fact]
    public async Task Saved_parts_are_shown_in_the_arranged_order_on_the_detail_and_in_the_list()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Save(browser, [
            ("Parts[0].Type", "emom"), ("Parts[0].Description", "Skill"), ("Parts[0].IntervalSeconds", "60"), ("Parts[0].IntervalCount", "10"), ("Parts[0].Result", "all"),
            ("Parts[1].Type", "for_time"), ("Parts[1].Description", "Fran"), ("Parts[1].Outcome", "finished"), ("Parts[1].TimeMin", "6"), ("Parts[1].TimeSec", "48"),
            ("Parts[2].Type", "free_form"), ("Parts[2].Description", "Cool-down")]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var detail = await (await browser.Get(response.Headers.Location!.OriginalString)).ReadHtml();
        Assert.Equal(["Partie 1", "Partie 2", "Partie 3"], detail.QuerySelectorAll("main .part-view .part-head .eyebrow").Select(e => e.TextContent));
        Assert.Equal(["EMOM", "For Time", "Libre"], detail.QuerySelectorAll("main .part-view h2 .tag-type").Select(t => t.TextContent));
        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Equal(["EMOM 10:00", "For Time", "Libre"], list.QuerySelectorAll("main .parts-summary .tag-type").Select(t => t.TextContent));
    }

    [Fact]
    public async Task One_invalid_part_saves_nothing_and_is_marked()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Save(browser, [("Parts[0].Type", "free_form"), ("Parts[0].Description", "Fine"), ("Parts[1].Type", "amrap"), ("Parts[1].Description", "Cindy"), ("Parts[1].DurationMin", ""), ("Parts[1].Rounds", "5")]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Null(page.QuerySelector("#partie-1 .tag-error"));
        Assert.Equal("À corriger", page.QuerySelector("#partie-2 .tag-error")!.TextContent);
        Assert.Equal(["#p2-dur-min"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Partie 2 : Indique la durée.", page.QuerySelector(".error-summary a")!.TextContent);
        Assert.Equal("Fine", page.QuerySelector("textarea#p1-desc")!.TextContent);
        Assert.Empty((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .card-link"));
    }

    private static async Task<IHtmlDocument> Post(HttpClient browser, (string, string)[] fields) =>
        await (await Save(browser, fields)).ReadHtml();

    private static async Task<HttpResponseMessage> Save(HttpClient browser, (string, string)[] fields)
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await browser.Post("/sessions/new", token, [("Date", "2026-12-03"), .. fields]);
    }
}
