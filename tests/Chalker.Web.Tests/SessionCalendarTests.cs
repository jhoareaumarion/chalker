using System.Globalization;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #211: see my sessions on a calendar. What the script does with the page is not covered here.
public class SessionCalendarTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    [Fact]
    public async Task The_week_of_today_is_shown_above_the_list_with_today_marked()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Log(browser, Today, FreeForm);

        var page = await (await browser.Get("/sessions")).ReadHtml();

        var week = Assert.Single(page.QuerySelectorAll("main [data-week]:not([hidden])"));
        Assert.Equal(DayOfWeek.Monday, Date(week.GetAttribute("data-week")!).DayOfWeek);
        Assert.Equal(7, week.QuerySelectorAll("[data-date]").Length);
        var today = week.QuerySelector($"[data-date='{Iso(Today)}']")!;
        Assert.Contains("is-today", today.ClassList);
        Assert.Equal("date", today.GetAttribute("aria-current"));
        Assert.Equal(Period(page).QuerySelector("strong")!.TextContent, Period(page).TextContent.Trim());
    }

    [Fact]
    public async Task A_day_shows_one_dot_per_session_four_at_most_hollow_when_planned()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var past = Today.AddDays(-10);
        for (var i = 0; i < 5; i++)
        {
            await Log(browser, past, FreeForm);
        }

        var tomorrow = Today.AddDays(1);
        await Plan(browser, tomorrow);

        var page = await (await browser.Get("/sessions")).ReadHtml();

        Assert.Equal(4, Day(page, past).QuerySelectorAll(".cal-dot.is-done").Length);
        Assert.Equal(4, Day(page, past).QuerySelectorAll(".cal-dot").Length);
        Assert.Single(Day(page, tomorrow).QuerySelectorAll(".cal-dot"));
        Assert.Empty(Day(page, tomorrow).QuerySelectorAll(".cal-dot.is-done"));
        Assert.Contains("planifiée", Day(page, tomorrow).GetAttribute("aria-label")!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_day_with_a_single_session_names_its_first_type_of_WOD_FORCE_and_RENFO()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        (string, string)[] strength = [("Type", "strength"), ("ForceCapMin", "10"), ("Lift", squat), ("Sets[0].Reps", "5"), ("Sets[0].Load", "80")];
        (string, string)[] renfo = [("Type", "accessory"), ("Description", "Gainage")];
        (string, string)[] amrap = [("Type", "amrap"), ("DurationMin", "12"), ("Description", "Cindy"), ("Rounds", "5")];
        await Log(browser, Today.AddDays(-1), strength, amrap);
        await Log(browser, Today.AddDays(-2), renfo, strength);
        await Log(browser, Today.AddDays(-3), FreeForm, renfo);
        await Log(browser, Today.AddDays(-4), FreeForm);
        await Log(browser, Today.AddDays(-5), amrap);
        await Log(browser, Today.AddDays(-5), renfo);

        var page = await (await browser.Get("/sessions")).ReadHtml();

        Assert.Equal(
            ["WOD", "FORCE", "RENFO", null, null],
            Enumerable.Range(1, 5).Select(i => Day(page, Today.AddDays(-i)).QuerySelector(".cal-type")?.TextContent));
    }

    [Fact]
    public async Task Plans_of_later_dates_sit_above_today_under_headings()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Log(browser, Today.AddDays(-1), FreeForm);
        await Log(browser, Today, FreeForm);
        await Plan(browser, Today.AddDays(3));

        var page = await (await browser.Get("/sessions")).ReadHtml();

        Assert.Equal(
            [DayLabel(Today.AddDays(3)), Iso(Today.AddDays(3)), $"Aujourd'hui · {Today.ToString("ddd d MMM", French)}", Iso(Today), DayLabel(Today.AddDays(-1)), Iso(Today.AddDays(-1))],
            page.QuerySelectorAll("main [data-session-list] > li").Select(li => li.GetAttribute("data-date") ?? li.TextContent));
    }

    [Fact]
    public async Task With_20_plans_ahead_the_page_still_reaches_today()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        for (var i = 1; i <= 20; i++)
        {
            await Plan(browser, Today.AddDays(i));
        }

        await Log(browser, Today, FreeForm);

        var page = await (await browser.Get("/sessions")).ReadHtml();

        Assert.Equal(21, page.QuerySelectorAll("main li.session-fold").Length);
        Assert.NotNull(page.QuerySelector($"main li.session-fold[data-date='{Iso(Today)}']"));
    }

    [Fact]
    public async Task A_day_links_to_its_card_on_a_list_long_enough_to_hold_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        for (var i = 1; i <= 21; i++)
        {
            await Log(browser, Today.AddDays(-i), FreeForm);
        }

        var page = await (await browser.Get("/sessions")).ReadHtml();

        var newest = Day(page, Today.AddDays(-1));
        Assert.Equal($"/sessions#session-{newest.GetAttribute("data-session")}", newest.GetAttribute("href"));
        var oldest = Day(page, Today.AddDays(-21));
        Assert.Equal($"/sessions?shown=40#session-{oldest.GetAttribute("data-session")}", oldest.GetAttribute("href"));
        var next = await (await browser.Get("/sessions?shown=40")).ReadHtml();
        Assert.NotNull(next.QuerySelector($"#session-{oldest.GetAttribute("data-session")}"));
    }

    [Fact]
    public async Task The_month_and_other_weeks_are_reached_without_script()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var past = Today.AddDays(-40);
        await Log(browser, past, FreeForm);

        var month = await (await browser.Get($"/sessions?cal=month&at={Iso(past)}")).ReadHtml();

        Assert.Equal("month", month.QuerySelector("main [data-calendar]")!.GetAttribute("data-view"));
        Assert.InRange(month.QuerySelectorAll("main [data-week]:not([hidden])").Length, 4, 6);
        Assert.Equal(past.ToString("MMM yyyy", CultureInfo.GetCultureInfo("fr-FR")), Period(month).QuerySelector("strong")!.TextContent, ignoreCase: true);
        Assert.Equal(Period(month).QuerySelector("strong")!.TextContent, Period(month).TextContent.Trim());
        Assert.StartsWith("/sessions?cal=month&at=", month.QuerySelector("main [data-step='1']")!.GetAttribute("href"), StringComparison.Ordinal);

        var week = await (await browser.Get($"/sessions?at={Iso(past)}")).ReadHtml();

        Assert.NotNull(week.QuerySelector($"main [data-week]:not([hidden]) [data-date='{Iso(past)}']"));
    }

    [Fact]
    public async Task The_calendar_holds_only_my_own_sessions()
    {
        var other = await _app.SignedInBrowser(StubUser.Member("calendar-athlete-b", "Athlete B"));
        await Log(other, Today, FreeForm);
        var me = await _app.SignedInBrowser(StubUser.Member("calendar-athlete-a", "Athlete A"));
        await Log(me, Today.AddDays(-1), FreeForm);

        var page = await (await me.Get("/sessions")).ReadHtml();

        Assert.Single(page.QuerySelectorAll("main [data-session]"));
        Assert.Empty(Day(page, Today).QuerySelectorAll(".cal-dot"));
    }

    private static readonly (string, string)[] FreeForm = [("Type", "free_form"), ("Description", "Run")];

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>The separator of a day, "Mercredi 16 déc.", with its year when it is not this one.</summary>
    private string DayLabel(DateOnly date)
    {
        var text = date.ToString(date.Year == Today.Year ? "dddd d MMM" : "dddd d MMM yyyy", French);
        return char.ToUpper(text[0], French) + text[1..];
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateOnly Date(string iso) => DateOnly.ParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static IElement Day(IHtmlDocument page, DateOnly date) => page.QuerySelector($"main [data-week] [data-date='{Iso(date)}']")!;

    private static IElement Period(IHtmlDocument page) => page.QuerySelector("main [data-period]:not([hidden])")!;

    private async Task Log(HttpClient browser, DateOnly date, params (string Name, string Value)[][] parts) =>
        await Save(browser, "/sessions/new", date, parts);

    /// <summary>Saves a plan through the proposal's page, as a single Renfo part.</summary>
    private async Task Plan(HttpClient browser, DateOnly date) =>
        await Save(browser, "/sessions/plan?skill=knee-push-up", date, [("Type", "accessory"), ("Description", "Renfo")]);

    private async Task Save(HttpClient browser, string path, DateOnly date, params (string Name, string Value)[][] parts)
    {
        _app.Time.Advance(TimeSpan.FromSeconds(1));
        var token = await browser.AntiforgeryToken("/sessions/new");
        (string, string)[] fields = [("Date", Iso(date)), .. parts.SelectMany((part, i) => part.Select(field => ($"Parts[{i}].{field.Name}", field.Value)))];
        var response = await browser.Post(path, token, fields);
        Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
    }

    private async Task<string> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken)).ToString();
    }
}
