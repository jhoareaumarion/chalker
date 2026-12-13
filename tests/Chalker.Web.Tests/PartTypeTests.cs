using System.Net;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #78: a part's type is chosen with five buttons, and the page holds the fields of every type.
public class PartTypeTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_type_is_six_radio_buttons_with_no_list_and_no_change_button()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/new")).ReadHtml();

        var radios = page.QuerySelectorAll("#partie-1 .seg-types input[type=radio][name='Parts[0].Type']");
        Assert.Equal(["amrap", "for_time", "emom", "strength", "accessory", "free_form"], radios.Select(r => r.GetAttribute("value")));
        Assert.Equal("Type", page.QuerySelector("#partie-1 fieldset:has(.seg-types) legend")!.TextContent);
        Assert.Null(page.QuerySelector("select[name$='.Type']"));
        Assert.Empty(page.QuerySelectorAll("button[name=Action][value^='type-']"));
    }

    [Fact]
    public async Task The_workout_text_is_one_field_shared_by_the_types_that_have_one()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");

        var page = await (await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "for_time"), ("Parts[0].Description", "21-15-9"), ("Action", "add"))).ReadHtml();

        var text = Assert.Single(page.QuerySelectorAll("#partie-1 textarea[name='Parts[0].Description']"));
        Assert.Equal("21-15-9", text.TextContent);
        Assert.NotNull(page.QuerySelector("#partie-1 .if-text textarea#p1-desc"));
    }

    [Fact]
    public async Task A_part_with_no_type_is_refused_and_points_to_the_type_buttons()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");

        var response = await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"), ("Parts[1].Description", "?"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        var link = Assert.Single(page.QuerySelectorAll(".error-summary li a"));
        Assert.Equal("#p2-t-amrap", link.GetAttribute("href"));
        Assert.Equal("Partie 2 : Choisis le type de la partie.", link.TextContent);
        Assert.Equal("Choisis le type de la partie.", page.QuerySelector("#p2-type-err")!.TextContent);
        Assert.Equal("true", page.QuerySelector("#p2-t-amrap")!.GetAttribute("aria-invalid"));
        Assert.Equal("À corriger", page.QuerySelector("#partie-2 .tag-error")!.TextContent);
    }

    [Fact]
    public async Task The_fields_of_the_other_types_are_ignored_even_when_invalid()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");

        var response = await browser.Post(
            "/sessions/new",
            token,
            ("Date", "2026-12-03"),
            ("Parts[0].Type", "free_form"),
            ("Parts[0].Description", "Run"),
            ("Parts[0].DurationMin", "x"),
            ("Parts[0].Rounds", "abc"),
            ("Parts[0].IntervalSeconds", "zz"),
            ("Parts[0].Outcome", "capped"),
            ("Parts[0].Load", "-3"),
            ("Parts[0].Sets[0].Reps", "-1"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var detail = await (await browser.Get(response.Headers.Location!.OriginalString)).ReadHtml();
        Assert.Equal(["Libre"], detail.QuerySelectorAll("main .session-fold-body > section:not(.lift-anatomy) h3.session-fold-part").Select(t => t.TextContent));
    }
}
