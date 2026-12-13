using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #26: log a training session with a free-form description.
public class LogSessionTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    [Fact]
    public async Task New_session_is_reached_from_the_sessions_page_with_today_pre_filled()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var sessions = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Equal("Nouvelle séance", sessions.QuerySelector("main a[href='/sessions/new']")!.TextContent.Trim());

        var page = await (await browser.Get("/sessions/new")).ReadHtml();
        Assert.Equal("datetime-local", page.QuerySelector("input#date")!.GetAttribute("type"));
        Assert.Equal(Minute(LocalNow), page.QuerySelector("input#date")!.GetAttribute("value"));
        // #257: a date to come plans the session, so the field takes one and says so.
        Assert.Null(page.QuerySelector("input#date")!.GetAttribute("max"));
        Assert.Equal("date-hint", page.QuerySelector("input#date")!.GetAttribute("aria-describedby"));
        // #79: no title; the notes come after the parts, with their hint.
        Assert.Null(page.QuerySelector("input#title"));
        Assert.True(page.QuerySelector("#partie-1")!.CompareDocumentPosition(page.QuerySelector("textarea#notes")!).HasFlag(AngleSharp.Dom.DocumentPositions.Following));
        Assert.Equal("Pour toute la séance : ressenti, contexte, douleurs.", page.QuerySelector("#notes-hint")!.TextContent);
        Assert.Equal("2000", page.QuerySelector("textarea#notes")!.GetAttribute("maxlength"));
        Assert.Equal("2000", page.QuerySelector("textarea#p1-desc")!.GetAttribute("maxlength"));
        // #78: the first part starts with no type, and says how to choose one.
        Assert.Equal([null], page.PartTypes());
        Assert.Equal(["AMRAP", "For Time", "EMOM", "Force", "Renfo", "Libre"], page.QuerySelectorAll("#partie-1 .seg-types label").Select(l => l.TextContent));
        Assert.Equal("Choisis le type : les champs de la partie s'affichent dessous.", page.QuerySelector("#partie-1 .if-untyped")!.TextContent);
    }

    [Fact]
    public async Task Today_is_the_date_in_the_configured_time_zone()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        // 23:30 UTC is already the next day in Paris. The next one, less than a day away, so the sign-in stays valid.
        var now = _app.Time.GetUtcNow();
        var lateEvening = new DateTimeOffset(now.Date, TimeSpan.Zero).AddHours(23).AddMinutes(30);
        _app.Time.SetUtcNow(lateEvening > now ? lateEvening : lateEvening.AddDays(1));
        var parisDay = DateOnly.FromDateTime(_app.Time.GetUtcNow().UtcDateTime).AddDays(1);

        var page = await (await browser.Get("/sessions/new")).ReadHtml();

        Assert.Equal(Minute(LocalNow), page.QuerySelector("input#date")!.GetAttribute("value"));
        Assert.StartsWith(Iso(parisDay), Minute(LocalNow), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, (await Log(browser, parisDay, "", "Run")).StatusCode);
        var tomorrow = await Log(browser, parisDay.AddDays(1), "", "Run");
        Assert.NotNull(await PlannedCard(browser, tomorrow));
    }

    // #257: a time later than now plans the session, on the same day too; a scored part refuses it (#122).
    [Fact]
    public async Task A_time_later_than_now_plans_the_session_unless_it_has_a_score()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        Task<HttpResponseMessage> At(DateTime at) => browser.Post("/sessions/new", token, ("Date", Minute(at)), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run"));

        var refused = await (await browser.Post("/sessions/new", token, Amrap(LocalNow.AddMinutes(1)))).ReadHtml();

        Assert.Contains("#date", refused.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Null(await PlannedCard(browser, await At(LocalNow)));
        Assert.NotNull(await PlannedCard(browser, await At(LocalNow.AddMinutes(1))));
    }

    // #257: validating a plan with a time to come moves it; a done session never becomes a plan.
    [Fact]
    public async Task A_plan_of_today_can_be_moved_to_later_but_a_done_session_cannot()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        (string, string)[] At(DateTime at) => [("Date", Minute(at)), ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run")];
        var planned = await browser.Post("/sessions/new", token, At(LocalNow.AddMinutes(1)));
        var card = planned.Headers.Location!.OriginalString;

        var moved = await browser.Post(Html.EditPath(card), token, At(LocalNow.AddMinutes(2)));

        Assert.NotNull(await PlannedCard(browser, moved));

        var done = await browser.Post("/sessions/new", token, At(LocalNow.AddDays(-1)));
        var refused = await browser.Post(Html.EditPath(done.Headers.Location!.OriginalString), token, At(LocalNow.AddDays(1)));
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
    }

    private static (string, string)[] Amrap(DateTime at) =>
        [("Date", Minute(at)), ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "10"), ("Parts[0].Description", "x"), ("Parts[0].Rounds", "1")];

    /// <summary>The planned card a save led to, or null when the session saved is a done one.</summary>
    private static async Task<AngleSharp.Dom.IElement?> PlannedCard(HttpClient browser, HttpResponseMessage saved)
    {
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var location = saved.Headers.Location!.OriginalString;
        var page = await (await browser.Get(location)).ReadHtml();
        return page.QuerySelector($"main li.session-fold.planned#{location[(location.IndexOf('#') + 1)..]}");
    }

    // #122: the column's default is what gave sessions saved before the change their time.
    [Fact]
    public async Task A_row_without_a_time_gets_midnight()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        Assert.Equal(HttpStatusCode.Redirect, (await Log(browser, Today, "", "Run")).StatusCode);
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();

        var defaults = await db.Database.SqlQueryRaw<string>("SELECT column_default AS \"Value\" FROM information_schema.columns WHERE table_name = 'sessions' AND column_name = 'performed_at'").ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["'00:00:00'::time without time zone"], defaults);
    }

    [Fact]
    public async Task A_past_date_is_accepted_and_a_future_date_with_a_score_is_refused_on_the_date_field()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        Assert.Equal(HttpStatusCode.Redirect, (await Log(browser, Today.AddYears(-2), "", "Run")).StatusCode);
        var response = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), [.. Amrap(LocalNow.AddDays(1)), ("Notes", "Demain")]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal("La séance n'a pas été enregistrée : 1 point à corriger", page.QuerySelector(".error-summary .alert-title")!.TextContent);
        Assert.Equal(["#date"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("true", page.QuerySelector("input#date")!.GetAttribute("aria-invalid"));
        Assert.Contains("ne peuvent pas être dans le futur", page.QuerySelector("#date-err")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("Demain", page.QuerySelector("textarea#notes")!.TextContent);
        Assert.Equal(1, await Count());
    }

    [Fact]
    public async Task Notes_and_description_are_checked_and_what_was_typed_is_kept()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Log(browser, Today, new string('n', 2001), "  \r\n ");

        var page = await response.ReadHtml();
        Assert.Equal("La séance n'a pas été enregistrée : 2 points à corriger", page.QuerySelector(".error-summary .alert-title")!.TextContent);
        Assert.Equal(["#p1-desc", "#notes"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Décris ce que tu as fait.", page.QuerySelector("#p1-desc-err")!.TextContent);
        Assert.Equal(new string('n', 2001), page.QuerySelector("textarea#notes")!.TextContent);
        Assert.Equal(0, await Count());

        response = await Log(browser, Today, new string('n', 2000), new string('d', 2001));
        page = await response.ReadHtml();
        Assert.Equal(["#p1-desc"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("La description fait 2000 caractères au plus.", page.QuerySelector("#p1-desc-err")!.TextContent);
    }

    [Fact]
    public async Task A_saved_session_shows_exactly_what_was_entered_with_line_breaks()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var date = new DateOnly(2026, 12, 3);

        var response = await Log(browser, date, "Peu dormi.\r\nBonnes sensations.", "21-15-9\r\nThrusters\r\n\r\nPull-ups");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Matches("^/sessions#session-[0-9a-f-]{36}$", response.Headers.Location!.OriginalString);
        var page = await Follow(browser, response);
        // #79: the date heads the session.
        Assert.EndsWith(", Jeu. 3 déc. 2026", page.QuerySelector("main summary h2")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("Peu dormi.\nBonnes sensations.", page.QuerySelector("main .prewrap")!.TextContent);
        var part = Assert.Single(page.QuerySelectorAll("main .session-fold-body > section:not(.lift-anatomy)"));
        Assert.Equal("Libre", part.QuerySelector("h3.session-fold-part")!.TextContent);
        Assert.Equal(["21-15-9", "Thrusters", "Pull-ups"], part.QuerySelectorAll(".wod-line").Select(l => l.TextContent));
    }

    [Fact]
    public async Task Without_notes_the_card_shows_none()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Follow(browser, await Log(browser, Today, "", "Open gym"));

        Assert.Null(page.QuerySelector("main .untitled"));
        Assert.Null(page.QuerySelector("main .prewrap"));
    }

    [Fact]
    public async Task Several_sessions_can_share_a_date()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        Assert.Equal(HttpStatusCode.Redirect, (await Log(browser, Today, "", "Run")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Log(browser, Today, "", "Row")).StatusCode);

        Assert.Equal(2, await Count());
    }

    [Fact]
    public async Task An_unknown_session_is_not_found()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get($"/sessions/{Guid.NewGuid()}/edit")).StatusCode);
    }

    [Fact]
    public Task Another_athlete_cannot_reach_my_session() =>
        _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            var saved = (await Log(athleteA, Today, "Mine", "Run")).Headers.Location!.OriginalString;
            return new IsolationCase(
                [(HttpMethod.Get, Html.EditPath(saved))],
                async owner =>
                {
                    var page = await (await owner.Get(saved)).ReadHtml();
                    Assert.Equal("Mine", page.QuerySelector("main .prewrap")!.TextContent);
                });
        });

    private static async Task<HttpResponseMessage> Log(HttpClient browser, DateOnly date, string notes, string description)
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await browser.Post("/sessions/new", token, ("Date", Iso(date)), ("Notes", notes), ("Parts[0].Type", "free_form"), ("Parts[0].Description", description));
    }

    private static async Task<IHtmlDocument> Follow(HttpClient browser, HttpResponseMessage redirect)
    {
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        return await (await browser.Get(redirect.Headers.Location!.OriginalString)).ReadHtml();
    }

    // Outside a request there is no current athlete: count through a context that sees every athlete's rows.
    // #79: the titles are deleted with their column, not kept out of sight.
    [Fact]
    public async Task Sessions_have_no_title_column()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();

        var columns = await db.Database.SqlQueryRaw<string>("SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_name = 'sessions'").ToListAsync(TestContext.Current.CancellationToken);

        Assert.Contains("notes", columns);
        Assert.DoesNotContain("title", columns);
    }

    private async Task<int> Count()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM sessions").SingleAsync(TestContext.Current.CancellationToken);
    }

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    private static string Minute(DateTime at) => at.ToString("yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
