using System.Net;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// ADR 0002: with htmx, a round trip of the session form replaces only the form, so the page keeps its scroll position.
public class SessionFormHtmxTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_session_form_is_sent_by_htmx_and_replaces_only_itself()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/new")).ReadHtml();

        Assert.NotNull(page.QuerySelector("head script[src^='/assets/htmx/htmx.min.js']"));
        Assert.Contains("\"allowEval\":false", page.QuerySelector("meta[name=htmx-config]")!.GetAttribute("content"), StringComparison.Ordinal);
        var form = page.QuerySelector("main form#session-form")!;
        Assert.Equal("", form.GetAttribute("hx-post"));
        Assert.Equal("#session-form", form.GetAttribute("hx-select"));
        Assert.Equal("outerHTML", form.GetAttribute("hx-swap"));
    }

    [Fact]
    public async Task A_structural_button_sent_by_htmx_returns_the_form_with_what_was_typed()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Send(browser, "/sessions/new", ("Date", "2026-12-01"), ("Notes", "Lundi"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"), ("Action", "add"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal("Lundi", page.QuerySelector("#session-form textarea#notes")!.TextContent);
        Assert.NotNull(page.QuerySelector("#session-form #partie-2"));
    }

    [Fact]
    public async Task Saving_from_htmx_loads_the_saved_session_as_a_page()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var created = await Send(browser, "/sessions/new", ("Date", "2026-12-01"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));

        Assert.Equal(HttpStatusCode.NoContent, created.StatusCode);
        var detail = Assert.Single(created.Headers.GetValues("HX-Redirect"));
        Assert.Matches("^/sessions#session-[0-9a-f-]{36}$", detail);

        var edited = await Send(browser, Html.EditPath(detail), ("Date", "2026-12-01"), ("Notes", "Mardi"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));

        Assert.Equal(HttpStatusCode.NoContent, edited.StatusCode);
        Assert.Equal(detail, Assert.Single(edited.Headers.GetValues("HX-Redirect")));
    }

    [Fact]
    public async Task A_refused_save_from_htmx_returns_the_form_with_its_errors()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Send(browser, "/sessions/new", ("Date", "2099-01-01"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("HX-Redirect"));
        Assert.NotNull((await response.ReadHtml()).QuerySelector("#session-form .error-summary"));
    }

    // #80: each structural button names what the focus goes to after the swap, and that element is in the form
    // and can take the focus.
    [Fact]
    public async Task Every_structural_button_names_a_focusable_place_to_return_to()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Send(browser, "/sessions/new", ("Date", "2026-12-01"), ("Parts[0].Type", "amrap"), ("Parts[1].Type", "strength"), ("Parts[1].ForceCapMin", "10"), ("Parts[1].Sets[0].Reps", "5"), ("Parts[1].Sets[0].Load", "80"), ("Parts[1].Sets[1].Reps", "5"), ("Parts[1].Sets[1].Load", "80"), ("Action", "mv-open-1"));

        var form = (await response.ReadHtml()).QuerySelector("#session-form")!;
        var buttons = form.QuerySelectorAll("button[name=Action]").ToList();
        // Adding a set leaves its own button in place, so the focus simply returns to it, without scrolling: it names
        // no other place. Removing one returns to that button.
        Assert.All(buttons.Where(b => !b.GetAttribute("value")!.StartsWith("addset-", StringComparison.Ordinal)), b => Assert.NotNull(b.GetAttribute("data-return")));
        Assert.All(buttons.Where(b => b.GetAttribute("value")!.StartsWith("addset-", StringComparison.Ordinal)), b => Assert.Null(b.GetAttribute("data-return")));
        Assert.Equal("p2-addset", form.QuerySelector("button[value=rmset-2-1]")!.GetAttribute("data-return"));
        // Closing the picker returns to the button that opened it; removing a part, to what takes its place.
        Assert.Equal("p1-mv-open", form.QuerySelector("button[value=mv-close-1]")!.GetAttribute("data-return"));
        Assert.Equal("p1-h", form.QuerySelector("button[value=remove-1]")!.GetAttribute("data-return"));
        Assert.Equal("add-h", form.QuerySelector("button[value=remove-2]")!.GetAttribute("data-return"));
        foreach (var button in buttons)
        {
            var back = button.GetAttribute("data-return");
            // Some buttons name what they are about to create: the next part, the picker of a closed movement list, and
            // the button that opens a picker once it is closed.
            var value = button.GetAttribute("value")!;
            if (back is null || (value == "add" && back == "p3-h") || (value.StartsWith("mv-open-", StringComparison.Ordinal) && back.EndsWith("-pick-h", StringComparison.Ordinal)) || back.EndsWith("-mv-open", StringComparison.Ordinal))
            {
                continue;
            }

            var target = form.QuerySelector($"#{back}");
            Assert.True(target is not null, $"{button.GetAttribute("value")} returns to #{back}, which is not in the form");
            Assert.True(target.GetAttribute("tabindex") == "-1" || target.LocalName is "button" or "input", $"#{back} cannot take the focus");
        }
    }

    [Fact]
    public async Task Moving_a_part_returns_to_the_part_where_it_now_is()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var before = (await (await Send(browser, "/sessions/new", ("Date", "2026-12-01"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"), ("Action", "add"))).ReadHtml()).QuerySelector("#session-form")!;
        Assert.Equal("p1-h", before.QuerySelector("button[value=up-2]")!.GetAttribute("data-return"));
        Assert.Equal("p2-h", before.QuerySelector("button[value=down-1]")!.GetAttribute("data-return"));

        var after = (await (await Send(browser, "/sessions/new", ("Date", "2026-12-01"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"), ("Parts[1].Type", "amrap"), ("Action", "up-2"))).ReadHtml()).QuerySelector("#session-form")!;
        Assert.Equal(["amrap", "free_form"], after.PartTypes());
    }

    private static async Task<HttpResponseMessage> Send(HttpClient browser, string path, params (string Name, string Value)[] fields)
    {
        var token = await browser.AntiforgeryToken(path);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative))
        {
            Content = new FormUrlEncodedContent([.. fields.Select(f => new KeyValuePair<string, string>(f.Name, f.Value)), new("__RequestVerificationToken", token)]),
        };
        request.Headers.Add("HX-Request", "true");
        return await browser.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
