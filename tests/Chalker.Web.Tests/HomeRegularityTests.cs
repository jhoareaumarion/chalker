using System.Globalization;
using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #613, ADR 0048, #1005 (ADR 0064 section 3): the tile « Séances » of « Forme » on the home page and the weekly target of the profile.
public class HomeRegularityTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    private DateOnly ThisMonday => Regularity.MondayOf(Today);

    private static AngleSharp.Dom.IElement? Block(AngleSharp.Html.Dom.IHtmlDocument page) => page.QuerySelector("main [data-home=kpi-sessions]");

    private static string Text(AngleSharp.Dom.IElement? element) => string.Join(' ', element!.QuerySelectorAll(".kpi-label, .kpi-value, .kpi-sub").Select(e => System.Text.RegularExpressions.Regex.Replace(e.TextContent.Replace('\u00A0', ' '), @"\s+", " ").Trim()));

    private async Task<HttpResponseMessage> Log(HttpClient browser, DateOnly date, bool plan = false)
    {
        _app.Time.Advance(TimeSpan.FromSeconds(1));
        var time = plan ? "T23:59" : "";
        var path = plan ? "/sessions/plan?skill=ring-row" : "/sessions/new";
        var response = await browser.Post(path, await browser.AntiforgeryToken("/sessions/new"),
            ("Date", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + time), ("Parts[0].Type", plan ? "accessory" : "free_form"), ("Parts[0].Description", "Run"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response;
    }

    private static Task<HttpResponseMessage> Choose(HttpClient browser, string target) =>
        browser.AntiforgeryToken("/profile/target").ContinueWith(t => browser.Post("/profile/target", t.Result, ("Target", target))).Unwrap();

    private static async Task<AngleSharp.Html.Dom.IHtmlDocument> Home(HttpClient browser) => await (await browser.Get("/")).ReadHtml();

    private static string Cells(AngleSharp.Dom.IElement tile) => string.Concat(tile.QuerySelectorAll(".kpi-weeks i").Select(i => i.ClassList.Contains("is-done") ? "#" : "."));

    [Fact]
    public async Task With_no_done_session_the_section_is_left_out_and_a_plan_counts_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        Assert.Null((await Home(browser)).QuerySelector("[data-home=forme]"));

        await Log(browser, Today.AddDays(1), plan: true);

        Assert.Null((await Home(browser)).QuerySelector("[data-home=forme]"));
    }

    [Fact]
    public async Task Without_a_target_the_tile_counts_this_weeks_done_sessions_and_offers_to_set_one_between_A_faire_and_Progression()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Log(browser, ThisMonday.AddDays(-14));
        await Log(browser, ThisMonday.AddDays(-7));
        await Log(browser, ThisMonday);
        await Log(browser, ThisMonday);
        await Log(browser, Today.AddDays(1), plan: true);

        var page = await Home(browser);
        var tile = Block(page)!;

        Assert.Equal("Séances 2 Fixer un objectif", Text(tile));
        Assert.Equal("/profile/target", tile.QuerySelector("a.stretched")!.GetAttribute("href"));
        Assert.Equal("Séances : 2 cette semaine, au moins une séance 2 semaines sur 2. Fixer un objectif", tile.QuerySelector("a.stretched")!.GetAttribute("aria-label"));
        Assert.Equal("##", Cells(tile));
        Assert.True(tile.QuerySelector(".kpi-weeks")!.HasAttribute("aria-hidden"));
        var headings = page.QuerySelectorAll("main h2").Select(h => h.Id).ToList();
        Assert.True(headings.IndexOf("h-todo") < headings.IndexOf("h-forme") && headings.IndexOf("h-forme") < headings.IndexOf("h-skills"));
        Assert.Null(page.QuerySelector("main [aria-labelledby=h-regularity]"));
        Assert.Null(page.QuerySelector("main [data-home=trends]"));
    }

    [Fact]
    public async Task With_a_target_the_tile_shows_the_ratio_and_a_missed_week_lowers_the_count_without_resetting_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        Assert.Equal(HttpStatusCode.Redirect, (await Choose(browser, "2")).StatusCode);
        foreach (var weeks in new[] { 4, 3, 1 })
        {
            await Log(browser, ThisMonday.AddDays(-7 * weeks));
            await Log(browser, ThisMonday.AddDays(-7 * weeks + 1));
        }

        await Log(browser, ThisMonday.AddDays(-14));
        await Log(browser, ThisMonday);

        var tile = Block(await Home(browser))!;

        Assert.Equal("Séances 1 / 2 3 sem. sur 4", Text(tile));
        Assert.Equal("##.#", Cells(tile));
        Assert.Null(tile.QuerySelector(".tag"));
    }

    [Fact]
    public async Task A_target_met_is_a_neutral_tag_and_the_first_week_has_no_weeks_line_or_cells()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Choose(browser, "1");
        await Log(browser, ThisMonday);

        var tile = Block(await Home(browser))!;

        Assert.Equal("Séances 1 / 1 Atteint Première semaine", Text(tile));
        Assert.Null(tile.QuerySelector(".kpi-weeks"));
        Assert.Equal("Séances : 1 sur 1 cette semaine, objectif atteint. Modifier l’objectif", tile.QuerySelector("a.stretched")!.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task The_week_is_the_one_of_my_zone_and_a_session_counts_in_the_week_of_its_own_date()
    {
        // Sunday 15:00 UTC: Sunday afternoon in Paris, already Monday in Kiritimati (UTC+14).
        var now = _app.Time.GetUtcNow();
        var sunday = now.AddDays(((int)DayOfWeek.Sunday - (int)now.DayOfWeek + 7) % 7).Date.AddHours(15);
        _app.Time.SetUtcNow(new DateTimeOffset(sunday < now.UtcDateTime ? sunday.AddDays(7) : sunday, TimeSpan.Zero));
        var paris = await _app.SignedInBrowser(StubUser.Member("reg-paris", "P"));
        var far = await _app.SignedInBrowser(StubUser.Member("reg-far", "F"));
        await far.Post("/profile/time-zone", await far.AntiforgeryToken("/profile"), ("Zone", "Pacific/Kiritimati"));
        var sundayDate = Today;
        Assert.Equal(DayOfWeek.Sunday, sundayDate.DayOfWeek);
        await Log(paris, sundayDate);
        await Log(far, sundayDate);

        Assert.Equal("Séances 1 Fixer un objectif", Text(Block(await Home(paris))));
        var kiritimati = Block(await Home(far))!;
        Assert.Equal("Séances 0 Fixer un objectif", Text(kiritimati));
        Assert.Equal("#", Cells(kiritimati));
    }

    [Fact]
    public async Task The_target_page_offers_none_and_1_to_7_with_my_choice_and_the_profile_lists_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/profile/target")).ReadHtml();
        Assert.Equal(["Aucun", "1", "2", "3", "4", "5", "6", "7"], page.QuerySelectorAll(".seg label").Select(l => l.TextContent));
        Assert.Equal("t-none", page.QuerySelector(".seg input[checked]")!.Id);
        var profile = await (await browser.Get("/profile")).ReadHtml();
        Assert.Contains("Aucun", profile.QuerySelector("a[href='/profile/target']")!.TextContent, StringComparison.Ordinal);

        var saved = await Choose(browser, "5");

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var after = await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml();
        Assert.Equal("Objectif enregistré.", after.QuerySelector("[role=status]")!.TextContent.Trim());
        Assert.Contains("5 / semaine", after.QuerySelector("a[href='/profile/target']")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("t-5", (await (await browser.Get("/profile/target")).ReadHtml()).QuerySelector(".seg input[checked]")!.Id);

        await Choose(browser, "none");

        Assert.Equal("t-none", (await (await browser.Get("/profile/target")).ReadHtml()).QuerySelector(".seg input[checked]")!.Id);
        Assert.Null(await Stored(StubUser.Member()));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("8")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("")]
    public async Task A_target_outside_1_to_7_is_refused_and_changes_nothing(string target)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Choose(browser, "3");

        var refused = await Choose(browser, target);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal((short)3, await Stored(StubUser.Member()));
    }

    [Fact]
    public async Task The_target_is_mine_only_and_the_column_refuses_a_value_outside_1_to_7()
    {
        var mine = await _app.SignedInBrowser(StubUser.Member("target-a", "A"));
        var other = await _app.SignedInBrowser(StubUser.Member("target-b", "B"));

        await Choose(mine, "6");

        Assert.Equal("t-none", (await (await other.Get("/profile/target")).ReadHtml()).QuerySelector(".seg input[checked]")!.Id);
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlRawAsync("update athletes set weekly_target = 8", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlRawAsync("update athletes set weekly_target = 0", TestContext.Current.CancellationToken));
    }

    private async Task<short?> Stored(StubUser user)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Athletes.AsNoTracking().Where(a => a.Subject == user.Subject).Select(a => a.WeeklyTarget).SingleAsync(TestContext.Current.CancellationToken);
    }
}
