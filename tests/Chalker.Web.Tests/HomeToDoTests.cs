using System.Globalization;
using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Chalker.Web.Tests.Infrastructure;

namespace Chalker.Web.Tests;

// #1004, ADR 0064 section 2: « À faire », one row of cards in a fixed order: the session of today (#610, #693), the
// sessions to rate (#611), the plans of past days, the PRs found; the banner of unsent sessions above it.
public class HomeToDoTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    // Noon in Paris, a fixed date after the real clock (it cannot go back), so that a day never changes during a test.
    public async ValueTask InitializeAsync()
    {
        await _app.InitializeAsync();
        _app.Time.SetUtcNow(new DateTimeOffset(2037, 6, 15, 10, 0, 0, TimeSpan.Zero));
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static async Task<string> Plan(HttpClient browser, string skill, DateOnly date, string time, params (string, string)[] parts)
    {
        (string, string)[] fields = parts.Length > 0 ? parts : [("Parts[0].Type", "accessory"), ("Parts[0].Description", "Renfo")];
        var saved = await browser.Post($"/sessions/plan?skill={skill}", await browser.AntiforgeryToken("/sessions/new"), [("Date", Iso(date) + "T" + time), .. fields]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        return Html.SessionId(saved.Headers.Location!.OriginalString);
    }

    private async Task<string> Log(HttpClient browser, DateOnly date, params (string, string)[] parts)
    {
        _app.Time.Advance(TimeSpan.FromSeconds(1));
        (string, string)[] fields = parts.Length > 0 ? parts : [("Parts[0].Type", "free_form"), ("Parts[0].Description", "Run")];
        var response = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), [("Date", Iso(date)), .. fields]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return Html.SessionId(response.Headers.Location!.OriginalString);
    }

    private static async Task Rate(HttpClient browser, string id)
    {
        var response = await browser.Post($"/sessions/{id}/rpe", await browser.AntiforgeryToken($"/sessions/{id}/rpe"), ("Rpe", "6"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private async Task<string> MovementId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken)).ToString();
    }

    private async Task Exec(string sql)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken);
    }

    private static async Task<IHtmlDocument> Home(HttpClient browser) => await (await browser.Get("/")).ReadHtml();

    private static IElement Section(IHtmlDocument page) => page.QuerySelector("main section[aria-labelledby=h-todo]")!;

    private static List<IElement> Cards(IHtmlDocument page) => [.. Section(page).QuerySelectorAll("ul.todo-row > li > article.todo-card")];

    /// <summary>Where each card leads: the session's id, or the page of the PRs found.</summary>
    private static List<string> Targets(IHtmlDocument page) =>
        [.. Cards(page).Select(c => c.QuerySelector("a.stretched")!.GetAttribute("href")!.Replace("/sessions/", "", StringComparison.Ordinal))];

    private static string Context(IElement card) => card.QuerySelector("p.muted.small")!.TextContent;

    private static IElement Start(IHtmlDocument page) => Section(page).QuerySelector(".btn-row a[href='/sessions/choose']")!;

    [Fact]
    public async Task With_no_card_the_section_says_so_above_the_primary_button_right_after_the_greeting()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Plan(browser, "ring-row", Today.AddDays(2), "10:00");

        var page = await Home(browser);
        var section = Section(page);

        Assert.Equal("À faire", section.QuerySelector("h2#h-todo")!.TextContent);
        Assert.Same(section, page.QuerySelector("[data-outbox-banner]")!.NextElementSibling);
        Assert.Same(page.QuerySelector("[data-outbox-banner]"), page.QuerySelector("main h1")!.ParentElement!.NextElementSibling);
        Assert.Equal("Rien de prévu aujourd’hui.", section.QuerySelector("p.muted")!.TextContent);
        Assert.Null(section.QuerySelector("ul.todo-row"));
        Assert.Null(section.QuerySelector("[data-todo-nav]"));
        Assert.Equal("btn btn-primary", Start(page).ClassName);
        Assert.Equal("Nouvelle séance", Start(page).TextContent.Trim());
        Assert.Single(section.QuerySelectorAll(".btn-row a"));
    }

    [Fact]
    public async Task The_cards_come_in_their_order_today_then_to_rate_then_past_plans_then_the_PRs_found_with_one_action_each()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        // A Force set of an old session heavier than every record: a PR found (ADR 0045).
        await Log(browser, Today.AddDays(-30), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", await MovementId("back squat")),
            ("Parts[0].Sets[0].Reps", "1"), ("Parts[0].Sets[0].Load", "105"));
        await Exec("DELETE FROM rep_max_records");
        // A plan cannot be dated in the past: two plans, then three days pass.
        var older = await Plan(browser, "ring-row", Today, "10:00");
        var newer = await Plan(browser, "knee-push-up", Today.AddDays(1), "10:00");
        _app.Time.Advance(TimeSpan.FromDays(3));
        browser = await _app.SignedInBrowser(StubUser.Member());
        var yesterday = await Log(browser, Today.AddDays(-1));
        var done = await Log(browser, Today);
        var plan = await Plan(browser, "ring-row", Today, "18:00");

        var page = await Home(browser);
        var cards = Cards(page);

        Assert.Equal([plan, done, yesterday, newer, older, "/records/offers"], Targets(page));
        Assert.All(cards, c => Assert.Equal("h3", c.QuerySelector(".item-title")!.TagName.ToLowerInvariant()));
        Assert.All(cards, c => Assert.NotNull(c.QuerySelector(".item-title svg.session-head-chev")));
        Assert.All(cards, c => Assert.Single(c.QuerySelectorAll(".todo-action > *")));

        Assert.Equal($"/sessions/{plan}/run", cards[0].QuerySelector(".todo-action a.run-chip")!.GetAttribute("href"));
        Assert.Equal("Prévue aujourd’hui", Context(cards[0]));
        Assert.Equal($"/sessions/{done}/rpe", cards[1].QuerySelector(".todo-action a.rpe-ask-chip")!.GetAttribute("href"));
        Assert.StartsWith("Faite aujourd’hui · ", Context(cards[1]), StringComparison.Ordinal);
        Assert.Equal($"/sessions/{yesterday}/rpe", cards[2].QuerySelector(".todo-action a.rpe-ask-chip")!.GetAttribute("href"));
        Assert.StartsWith("Hier · ", Context(cards[2]), StringComparison.Ordinal);
        var validate = cards[3].QuerySelector(".todo-action a.btn")!;
        Assert.Equal($"/sessions/{newer}/edit", validate.GetAttribute("href"));
        Assert.Equal("Valider", validate.TextContent.Trim());
        Assert.EndsWith(", à valider", Context(cards[3]), StringComparison.Ordinal);
        Assert.Equal($"/sessions/{older}/edit", cards[4].QuerySelector(".todo-action a.btn")!.GetAttribute("href"));
        Assert.Equal("1 PR trouvé", cards[5].QuerySelector(".item-title")!.TextContent);
        Assert.Equal("Voir les PR", cards[5].QuerySelector(".todo-action a.stretched")!.TextContent.Trim());

        // Six cards: the arrows and the count, for the script to show; « Nouvelle séance » plain, as a session of today shows.
        var nav = Section(page).QuerySelector(".title-row [data-todo-nav]")!;
        Assert.True(nav.HasAttribute("hidden"));
        Assert.Equal("1 / 6", nav.QuerySelector("[data-todo-count]")!.TextContent);
        Assert.Equal(["Carte précédente", "Carte suivante"], nav.QuerySelectorAll("button").Select(b => b.GetAttribute("aria-label")));
        Assert.Equal("btn", Start(page).ClassName);
        Assert.Null(Section(page).QuerySelector("p.muted:not(.small)"));
    }

    [Fact]
    public async Task Of_two_plans_today_the_earliest_shows_even_when_its_time_has_passed_and_the_next_takes_its_place_once_gone()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var late = await Plan(browser, "knee-push-up", Today, "21:00");
        var early = await Plan(browser, "ring-row", Today, "07:00");

        var page = await Home(browser);

        Assert.Equal([early], Targets(page));
        Assert.NotNull(Cards(page)[0].QuerySelector("a.run-chip"));
        // One card: no arrows, no count.
        Assert.Null(Section(page).QuerySelector("[data-todo-nav]"));

        await Exec($"DELETE FROM sessions WHERE id = '{early}'");

        Assert.Equal([late], Targets(await Home(browser)));
    }

    [Fact]
    public async Task One_done_session_today_shows_with_the_RPE_chip_then_with_its_rating_which_is_not_a_link()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var id = await Log(browser, Today);

        var page = await Home(browser);

        Assert.Equal([id], Targets(page));
        Assert.NotNull(Cards(page)[0].QuerySelector("a.rpe-ask-chip"));
        Assert.Equal("btn", Start(page).ClassName);

        await Rate(browser, id);
        page = await Home(browser);

        var card = Assert.Single(Cards(page));
        Assert.Null(card.QuerySelector(".rpe-ask-chip"));
        Assert.Equal("span", card.QuerySelector(".todo-action .rpe-chip")!.TagName.ToLowerInvariant());
        Assert.Contains("RPE 6", card.QuerySelector(".rpe-chip")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("btn", Start(page).ClassName);
    }

    [Fact]
    public async Task The_latest_rated_session_gives_way_to_an_earlier_one_without_RPE_and_is_not_repeated()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var earlier = await Log(browser, Today);
        var latest = await Log(browser, Today);
        await Rate(browser, latest);

        Assert.Equal([earlier], Targets(await Home(browser)));
    }

    [Fact]
    public async Task Of_two_sessions_without_RPE_the_latest_comes_first_and_the_other_follows_with_the_same_chip()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var earlier = await Log(browser, Today);
        var latest = await Log(browser, Today);

        var page = await Home(browser);

        Assert.Equal([latest, earlier], Targets(page));
        Assert.All(Cards(page), c => Assert.NotNull(c.QuerySelector("a.rpe-ask-chip")));
        Assert.Equal("1 / 2", Section(page).QuerySelector("[data-todo-count]")!.TextContent);
    }

    [Fact]
    public async Task Without_a_session_of_today_the_row_starts_with_the_one_to_rate_and_the_button_is_primary()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var yesterday = await Log(browser, Today.AddDays(-1));
        await Log(browser, Today.AddDays(-3));

        var page = await Home(browser);

        Assert.Equal([yesterday], Targets(page));
        Assert.Equal("btn btn-primary", Start(page).ClassName);

        await Rate(browser, yesterday);
        Assert.Empty(Cards(await Home(browser)));
    }

    [Fact]
    public async Task A_plan_of_a_past_day_is_no_longer_the_session_of_today_but_a_plan_to_validate()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var plan = await Plan(browser, "ring-row", Today, "10:00");
        _app.Time.Advance(TimeSpan.FromDays(1));
        browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Home(browser);

        Assert.Equal([plan], Targets(page));
        Assert.Null(Cards(page)[0].QuerySelector(".run-chip"));
        Assert.Equal($"/sessions/{plan}/edit", Cards(page)[0].QuerySelector(".todo-action a.btn")!.GetAttribute("href"));
        Assert.Equal("btn btn-primary", Start(page).ClassName);
    }

    [Fact]
    public async Task A_loaded_plan_is_summed_up_by_its_title_and_its_movements_without_the_warm_up_Force_lifts_first_three_then_the_count()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var plan = await Plan(browser, "ring-row", Today, "18:00",
            ("Parts[0].Type", "accessory"), ("Parts[0].Warmup", "true"), ("Parts[0].Movements[0]", await MovementId("air squat")), ("Parts[0].Reps[0]", "20"),
            ("Parts[1].Type", "accessory"),
            ("Parts[1].Movements[0]", await MovementId("walking lunge")), ("Parts[1].Reps[0]", "10"),
            ("Parts[1].Movements[1]", await MovementId("arch hold")), ("Parts[1].Reps[1]", "10"),
            ("Parts[1].Movements[2]", await MovementId("push-up")), ("Parts[1].Reps[2]", "10"),
            ("Parts[1].Movements[3]", await MovementId("romanian deadlift")), ("Parts[1].Reps[3]", "12"),
            ("Parts[2].Type", "strength"), ("Parts[2].ForceCapMin", "20"), ("Parts[2].Lift", await MovementId("back squat")),
            ("Parts[2].Sets[0].Reps", "3"), ("Parts[2].Sets[0].Load", "80"));

        var card = Assert.Single(Cards(await Home(browser)));

        Assert.Equal($"/sessions/{plan}", card.QuerySelector("h3 a.stretched")!.GetAttribute("href"));
        Assert.EndsWith(" + Force 20′", card.QuerySelector("h3 a.stretched")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("Prévue aujourd’hui", Context(card));
        var moves = card.QuerySelector("p.todo-moves")!;
        Assert.Equal("Back squat, Walking lunge, Arch hold +2", moves.TextContent);
        Assert.Equal("+2", moves.QuerySelector(".muted")!.TextContent);
        // Summed up, never detailed: no sets, reps, loads or pictograms.
        Assert.DoesNotContain("80", card.TextContent, StringComparison.Ordinal);
        Assert.Null(card.QuerySelector("svg.figure, .tile, .score-band"));
    }

    [Fact]
    public async Task The_outbox_banner_is_hidden_for_the_script_to_fill_from_the_phone()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var banner = (await Home(browser)).QuerySelector("main .alert[data-outbox-banner]")!;

        Assert.True(banner.HasAttribute("hidden"));
        Assert.Equal("/outbox", banner.QuerySelector("a.btn")!.GetAttribute("href"));
        Assert.Equal("Voir", banner.QuerySelector("a.btn")!.TextContent);
        var title = banner.QuerySelector("strong")!;
        Assert.Equal("1 saisie à envoyer", title.GetAttribute("data-one"));
        Assert.Equal("{0} saisies à envoyer", title.GetAttribute("data-many"));
        Assert.Equal("1 saisie à corriger", title.GetAttribute("data-refused-one"));
        Assert.Equal("Sur ton téléphone. Elles partiront avec du réseau.", banner.QuerySelector("[data-outbox-banner-text]")!.TextContent);
    }

    [Fact]
    public async Task No_session_is_shown_twice_in_the_row()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Log(browser, Today.AddDays(-1));
        await Log(browser, Today);
        await Log(browser, Today);
        await Plan(browser, "ring-row", Today, "09:00");

        var targets = Targets(await Home(browser));

        Assert.Equal(4, targets.Count);
        Assert.Equal(targets.Count, targets.Distinct().Count());
    }

    // ADR 0005: another athlete's sessions and PRs found are never a card of mine.
    [Fact]
    public async Task Another_athletes_sessions_and_PRs_found_are_not_on_my_row()
    {
        var other = await _app.SignedInBrowser(StubUser.Member("todo-other", "Other"));
        await Plan(other, "ring-row", Today, "18:00");
        _app.Time.Advance(TimeSpan.FromDays(2));
        other = await _app.SignedInBrowser(StubUser.Member("todo-other", "Other"));
        await Plan(other, "ring-row", Today, "18:00");
        await Log(other, Today.AddDays(-1));
        await Log(other, Today.AddDays(-30), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", await MovementId("back squat")),
            ("Parts[0].Sets[0].Reps", "1"), ("Parts[0].Sets[0].Load", "105"));
        await Exec("DELETE FROM rep_max_records");
        Assert.Equal(4, Cards(await Home(other)).Count);

        var me = await _app.SignedInBrowser(StubUser.Member());
        var page = await Home(me);

        Assert.Empty(Cards(page));
        Assert.Equal("Rien de prévu aujourd’hui.", Section(page).QuerySelector("p.muted")!.TextContent);
    }
}
