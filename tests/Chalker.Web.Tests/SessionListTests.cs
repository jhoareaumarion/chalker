using System.Net;
using Chalker.Web.Tests.Infrastructure;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Web.Tests;

// #30: see my past sessions.
public class SessionListTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    [Fact]
    public async Task Without_sessions_an_empty_state_offers_a_new_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions")).ReadHtml();

        Assert.Equal("Aucune séance pour l'instant", page.QuerySelector("main .empty h2")!.TextContent);
        Assert.Equal("/sessions/choose?from=sessions", page.QuerySelector("main .empty a.btn-primary")!.GetAttribute("href"));
        Assert.Empty(page.QuerySelectorAll("main .session-fold"));
    }

    [Fact]
    public async Task Sessions_are_listed_newest_date_first_then_newest_created_first()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var old = await Log(browser, Today.AddDays(-2));
        var morning = await Log(browser, Today);
        var yesterday = await Log(browser, Today.AddDays(-1));
        var evening = await Log(browser, Today);

        var page = await (await browser.Get("/sessions")).ReadHtml();

        Assert.Equal([evening, morning, yesterday, old], Links(page));
    }

    [Fact]
    public async Task A_row_is_headed_by_the_date_shows_each_part_type_and_holds_its_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var date = new DateOnly(2026, 12, 3);
        var detail = await Log(browser, date);

        var page = await (await browser.Get("/sessions")).ReadHtml();

        // #79: a session has no title; its parts head its card.
        var row = Assert.Single(page.QuerySelectorAll("main .session-fold"));
        Assert.Equal("Libre, Jeu. 3 déc. 2026", row.QuerySelector("h2.item-title")!.TextContent);
        Assert.Null(row.QuerySelector(".eyebrow, .untitled"));
        Assert.StartsWith("day-", row.PreviousElementSibling!.Id, StringComparison.Ordinal);
        Assert.Equal(["Run"], row.QuerySelectorAll(".session-fold-lines .part-written li").Select(l => l.TextContent));
        Assert.Null(row.QuerySelector(".score-band"));
        Assert.Equal(detail, row.QuerySelector("h2 a.stretched")!.GetAttribute("href"));
    }

    [Fact]
    public async Task More_than_20_sessions_are_shown_20_at_a_time_with_a_way_to_the_next_20()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        for (var i = 1; i <= 21; i++)
        {
            await Log(browser, Today.AddDays(-i));
        }

        var first = await (await browser.Get("/sessions")).ReadHtml();

        Assert.Equal(20, first.QuerySelectorAll("main .session-fold").Length);
        var more = first.QuerySelector("main a.btn-block[href^='/sessions?shown=']")!;
        Assert.Equal("Afficher les 20 suivantes", more.TextContent);
        Assert.Equal("/sessions?shown=40#s-21", more.GetAttribute("href"));

        var next = await (await browser.Get("/sessions?shown=40")).ReadHtml();

        Assert.Equal(21, next.QuerySelectorAll("main .session-fold").Length);
        Assert.Equal($"Libre, {SessionDate.Heading(Today.AddDays(-21), "ddd d MMM yyyy")}", next.QuerySelector("main #s-21")!.TextContent);
        Assert.Null(next.QuerySelector("main a.btn-block[href^='/sessions?shown=']"));
    }

    [Fact]
    public async Task Saving_an_old_session_leads_to_a_list_long_enough_to_hold_its_card()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        for (var i = 1; i <= 20; i++)
        {
            await Log(browser, Today.AddDays(-i));
        }

        var saved = await Log(browser, Today.AddDays(-30));

        // The page of the session goes back to a list long enough to hold its card.
        var back = (await (await browser.Get(saved)).ReadHtml()).QuerySelector("main .back-title a")!.GetAttribute("href")!;
        Assert.StartsWith("/sessions?shown=40#session-", back, StringComparison.Ordinal);
        Assert.NotNull((await (await browser.Get(back)).ReadHtml()).QuerySelector($"main li.session-fold#{back[(back.IndexOf('#') + 1)..]}"));
    }

    [Fact]
    public async Task The_list_holds_only_my_own_sessions()
    {
        var other = await _app.SignedInBrowser(StubUser.Member("list-athlete-b", "Athlete B"));
        await Log(other, Today);
        var me = await _app.SignedInBrowser(StubUser.Member("list-athlete-a", "Athlete A"));
        var mine = await Log(me, Today);

        var page = await (await me.Get("/sessions")).ReadHtml();

        Assert.Equal([mine], Links(page));
    }

    // #122: sessions of one day are listed by time, latest first, whatever the order of entry; the card does not show it.
    [Fact]
    public async Task Sessions_of_the_same_day_are_listed_by_their_time_without_showing_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        foreach (var at in new[] { "2026-12-03T18:30", "2026-12-03T07:15", "2026-12-03T12:00" })
        {
            _app.Time.Advance(TimeSpan.FromSeconds(1));
            var saved = await browser.Post("/sessions/new", token, ("Date", at), ("Parts[0].Type", "free_form"), ("Parts[0].Description", at[^5..]));
            Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        }

        var page = await (await browser.Get("/sessions")).ReadHtml();

        Assert.Equal(["18:30", "12:00", "07:15"], page.QuerySelectorAll("main li.session-fold .session-fold-lines .part-written li").Select(l => l.TextContent));
        Assert.All(page.QuerySelectorAll("main li.session-fold h2"), h => Assert.Equal("Libre, Jeu. 3 déc. 2026", h.TextContent));
        var id = page.QuerySelectorAll("main li.session-fold")[1].Id!["session-".Length..];
        var editing = await (await browser.Get($"/sessions/{id}/edit?form=full")).ReadHtml();
        Assert.Equal("2026-12-03T12:00", editing.QuerySelector("input#date")!.GetAttribute("value"));
    }

    // #102, #558: one line per part; the card does not open, it leads to the session's page.
    [Fact]
    public async Task A_card_leads_to_its_page_with_its_parts_on_one_line_each()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        var saved = await browser.Post("/sessions/new", token, ("Date", "2026-12-03"),
            ("Parts[0].Type", "emom"), ("Parts[0].IntervalCount", "10"), ("Parts[0].IntervalSeconds", "60"), ("Parts[0].Description", "10 thrusters\n10 burpees"), ("Parts[0].TotalReps", "100"),
            ("Parts[1].Type", "amrap"), ("Parts[1].Times", "2"), ("Parts[1].DurationMin", "12"), ("Parts[1].Description", "x"), ("Parts[1].Rounds", "5"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        var card = (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector("main li.session-fold")!;

        // Nothing opens or folds, and a chevron points to the side.
        Assert.Null(card.QuerySelector("details"));
        Assert.Equal(saved.Headers.Location!.OriginalString, card.QuerySelector("h2 a.stretched")!.GetAttribute("href"));
        Assert.Equal("EMOM 10′ + 2× AMRAP 12′, Jeu. 3 déc. 2026", card.QuerySelector("h2")!.TextContent);
        Assert.EndsWith("#i-chevron", card.QuerySelector(".session-head > svg use")!.GetAttribute("href"), StringComparison.Ordinal);
        Assert.Empty(card.QuerySelectorAll(".session-fold-body, .line-menu, .part-fold-actions"));
        var parts = card.QuerySelectorAll(".session-fold-lines > .part-tiles").ToList();
        Assert.Equal(["EMOM 10′", "2× AMRAP 12′"], parts.Select(p => p.QuerySelector(".part-kind")!.TextContent));
        // With several scores, each is named by its part.
        Assert.Equal(["EMOM 10′ 100 reps", "2× AMRAP 12′ 5t"], card.QuerySelectorAll(".score-band .score-hero-item").Select(i => i.TextContent));
        Assert.Equal(["10 thrusters", "10 burpees"], parts[0].QuerySelectorAll(".part-written li").Select(l => l.TextContent));
    }

    // M15: the score is under the title, its type before it only when there are several, the effort on its line.
    [Fact]
    public async Task The_score_is_under_the_title_with_its_type_only_when_there_are_several_and_the_effort_beside_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        string Id(HttpResponseMessage saved) => Html.SessionId(saved.Headers.Location!.OriginalString);
        var one = Id(await browser.Post("/sessions/new", token, ("Date", "2026-12-01"), ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Description", "x"), ("Parts[0].Rounds", "5"), ("Parts[0].ExtraReps", "12"), ("Rpe", "7")));
        var free = Id(await browser.Post("/sessions/new", token, ("Date", "2026-12-02"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "x"), ("Rpe", "5")));
        var renfo = Id(await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "accessory"), ("Parts[0].Description", "curls"), ("Parts[0].Load", "12,5")));

        var page = await (await browser.Get("/sessions")).ReadHtml();

        var band = page.QuerySelector($"#session-{one} > .score-band")!;
        Assert.Equal("5t + 12", band.QuerySelector(".score-hero")!.TextContent);
        Assert.Empty(band.QuerySelectorAll(".score-kind"));
        Assert.Equal("RPE 7 · Assez difficile", band.QuerySelector(".rpe-chip")!.TextContent);
        // The title, then the band, then the parts.
        Assert.True(band.PreviousElementSibling!.ClassList.Contains("session-head") && band.NextElementSibling!.ClassList.Contains("session-fold-lines"));
        // A session without a score shows its effort alone; one without either has no band; a Renfo has no score there.
        Assert.Null(page.QuerySelector($"#session-{free} .score-hero"));
        Assert.Equal("RPE 5 · Assez facile", page.QuerySelector($"#session-{free} .score-band .rpe-chip")!.TextContent);
        Assert.Null(page.QuerySelector($"#session-{renfo} .score-band"));
        Assert.Empty(page.QuerySelectorAll("main .part-label .parts-summary-score"));
    }

    // #211, #558: Modifier opens the session on its own page, from the page of the session; "Précédent" and saving return to that page.
    [Fact]
    public async Task Modifier_opens_the_edit_page_from_the_session_page_and_saving_returns_to_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await Log(browser, new DateOnly(2026, 12, 3));
        await Log(browser, new DateOnly(2026, 12, 4));
        var id = Html.SessionId(detail);

        // The card has no menu and no button: its page has the actions.
        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Empty(list.QuerySelectorAll($"#session-{id} .line-menu, #session-{id} .btn"));
        var page = await (await browser.Get(detail)).ReadHtml();
        var buttons = page.QuerySelectorAll("main .btn-row a").ToList();
        Assert.Equal(["Refaire un autre jour"], buttons.Select(b => b.TextContent.Trim()));
        Assert.Equal($"/sessions/{id}/edit", page.QuerySelector("main .session-head a.btn")!.GetAttribute("href"));
        Assert.Equal($"/sessions/new/filled?from={id}", buttons[0].GetAttribute("href"));
        Assert.Equal($"/sessions/{id}/delete", page.QuerySelector("main .session-head a.btn-danger")!.GetAttribute("href"));

        var editing = await (await browser.Get($"/sessions/{id}/edit?form=full")).ReadHtml();
        Assert.Equal($"/sessions/{id}", editing.QuerySelector("main a.text-link")!.GetAttribute("href"));
        Assert.Equal("Précédent", editing.QuerySelector("main a.text-link")!.TextContent.Trim());
        Assert.Equal("Run", editing.QuerySelector("form#session-form #p1-desc")!.TextContent);
        Assert.Empty(editing.QuerySelectorAll("main [data-calendar], main .session-fold"));
        Assert.Null(editing.QuerySelector("form#session-form .actionbar a"));

        var token = await browser.AntiforgeryToken($"/sessions/{id}/edit");
        var refused = await (await browser.Post($"/sessions/{id}/edit", token, ("Date", ""), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"))).ReadHtml();
        Assert.NotNull(refused.QuerySelector("form#session-form .error-summary"));

        var response = await browser.Post($"/sessions/{id}/edit", token, ("Date", "2026-12-02"), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Row"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/sessions/{id}", response.Headers.Location!.OriginalString);
        var after = (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector($"#session-{id}")!;
        Assert.Equal("Libre, Mer. 2 déc. 2026", after.QuerySelector("h2")!.TextContent);
        Assert.Equal("Row", after.QuerySelector(".session-fold-lines .part-written li")!.TextContent);
    }

    /// <summary>Logs a session and returns the address of its page. Time moves on a second, so creation times differ.</summary>
    private static IEnumerable<string?> Links(AngleSharp.Html.Dom.IHtmlDocument page) =>
        page.QuerySelectorAll("main li.session-fold").Select(li => (string?)$"/sessions/{li.Id!["session-".Length..]}");

    private async Task<string> Log(HttpClient browser, DateOnly date)
    {
        _app.Time.Advance(TimeSpan.FromSeconds(1));
        var token = await browser.AntiforgeryToken("/sessions/new");
        var response = await browser.Post("/sessions/new", token, ("Date", date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)), ("Notes", ""), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }
}
