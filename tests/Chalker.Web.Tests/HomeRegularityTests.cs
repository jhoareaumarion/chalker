using System.Globalization;
using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #613, ADR 0048: the Régularité block of the home page and the weekly target of the profile.
public class HomeRegularityTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    private DateOnly ThisMonday => Regularity.MondayOf(Today);

    private static AngleSharp.Dom.IElement? Block(AngleSharp.Html.Dom.IHtmlDocument page) => page.QuerySelector("main section[aria-labelledby=h-regularity]");

    private static string Text(AngleSharp.Dom.IElement? element) => System.Text.RegularExpressions.Regex.Replace(element!.TextContent.Replace('\u00A0', ' '), @"\s+", " ").Trim();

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

    [Fact]
    public async Task With_no_done_session_the_block_is_left_out_and_a_plan_counts_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        Assert.Null(Block(await Home(browser)));

        await Log(browser, Today.AddDays(1), plan: true);

        Assert.Null(Block(await Home(browser)));
    }

    [Fact]
    public async Task Without_a_target_it_counts_this_weeks_done_sessions_and_the_weeks_with_one_and_offers_to_set_a_target_after_En_attente_and_before_Mes_PR()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Log(browser, ThisMonday.AddDays(-14));
        await Log(browser, ThisMonday.AddDays(-7));
        await Log(browser, ThisMonday);
        await Log(browser, ThisMonday);
        await Log(browser, Today.AddDays(1), plan: true);

        var page = await Home(browser);
        var block = Block(page)!;

        Assert.Equal("RégularitéFixer un objectif 2 séances cette semaine Au moins une séance 2 semaines sur 2", Text(block));
        Assert.Equal("/profile/target", block.QuerySelector("a.btn")!.GetAttribute("href"));
        Assert.Null(block.QuerySelector("progress"));
        Assert.Equal(2, block.QuerySelectorAll("[data-home=weeks] i.is-done").Length);
        Assert.Equal(2, block.QuerySelectorAll("[data-home=weeks] i").Length);
        var headings = page.QuerySelectorAll("main h2").Select(h => h.Id).ToList();
        Assert.True(headings.IndexOf("h-today") < headings.IndexOf("h-regularity") && headings.IndexOf("h-regularity") < headings.IndexOf("h-skills"));
    }

    [Fact]
    public async Task With_a_target_it_shows_the_progress_and_a_missed_week_lowers_the_count_without_resetting_it()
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

        var block = Block(await Home(browser))!;

        Assert.Equal("RégularitéModifier l'objectif 1 sur 2 cette semaine Objectif tenu 3 semaines sur 4", Text(block));
        Assert.Equal("1", block.QuerySelector("progress")!.GetAttribute("value"));
        Assert.Equal("2", block.QuerySelector("progress")!.GetAttribute("max"));
        Assert.Equal([true, true, false, true], block.QuerySelectorAll("[data-home=weeks] i").Select(i => i.ClassList.Contains("is-done")));
        Assert.Null(block.QuerySelector(".tag"));
    }

    [Fact]
    public async Task A_target_met_is_a_neutral_tag_and_the_first_week_has_no_regularity_line()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Choose(browser, "1");
        await Log(browser, ThisMonday);

        var block = Block(await Home(browser))!;

        Assert.Equal("RégularitéModifier l'objectif 1 sur 1 cette semaine Objectif atteint", Text(block));
        Assert.Null(block.QuerySelector("[data-home=weeks-line]"));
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

        Assert.Contains("1 séance cette semaine", Text(Block(await Home(paris))), StringComparison.Ordinal);
        var kiritimati = Text(Block(await Home(far)));
        Assert.Contains("0 séance cette semaine", kiritimati, StringComparison.Ordinal);
        Assert.Contains("1 semaine sur 1", kiritimati, StringComparison.Ordinal);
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
