using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #612, ADR 0048: the Mes PR block of the home page.
public class HomePrsTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static AngleSharp.Dom.IElement? Block(AngleSharp.Html.Dom.IHtmlDocument page) => page.QuerySelector("main section[aria-labelledby=h-prs]");

    private async Task Record(HttpClient browser, string liftKey, int reps, string load, DateOnly date)
    {
        var lift = await LiftId(liftKey);
        var response = await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", lift.ToString()), ("Reps", reps.ToString(CultureInfo.InvariantCulture)), ("Load", load), ("Date", Iso(date)), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task With_no_recent_PR_the_block_is_left_out_and_a_typed_first_record_is_not_a_recent_PR()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        Assert.Null(Block(await (await browser.Get("/")).ReadHtml()));

        await Record(browser, "back squat", 1, "100", Today.AddDays(-2));
        await Record(browser, "deadlift", 1, "120", Today.AddDays(-120));
        await Record(browser, "deadlift", 1, "130", Today.AddDays(-100));

        Assert.Null(Block(await (await browser.Get("/")).ReadHtml()));
    }

    [Fact]
    public async Task The_three_latest_PRs_come_newest_first_with_their_gain_and_open_the_lift_and_come_after_En_attente()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "100", Today.AddDays(-80));
        await Record(browser, "back squat", 1, "102.5", Today.AddDays(-5));
        await Record(browser, "back squat", 1, "101", Today.AddDays(-4));
        await Record(browser, "deadlift", 3, "120", Today.AddDays(-70));
        await Record(browser, "deadlift", 3, "125", Today.AddDays(-3));
        await Record(browser, "snatch", 1, "60", Today.AddDays(-60));
        await Record(browser, "snatch", 1, "62", Today.AddDays(-30));

        var page = await (await browser.Get("/")).ReadHtml();

        var block = Block(page)!;
        Assert.Equal("Mes PR", block.QuerySelector("h2")!.TextContent);
        Assert.Equal("/prs", block.QuerySelector(".title-actions a")!.GetAttribute("href"));
        var rows = block.QuerySelectorAll("ul.list > li > a.row").ToList();
        Assert.Equal(["Deadlift", "Back squat", "Snatch"], rows.Select(r => r.QuerySelector(".row-title")!.TextContent));
        Assert.Equal(["3RM · 125\u00a0kg", "1RM · 102,5\u00a0kg", "1RM · 62\u00a0kg"], rows.Select(r => r.QuerySelector("strong")!.TextContent));
        Assert.Equal(["+5 kg", "+2,5 kg", "+2 kg"], rows.Select(r => r.QuerySelector(".delta-up")!.TextContent.Trim()));
        Assert.All(rows, r => Assert.StartsWith("/lifts/", r.GetAttribute("href"), StringComparison.Ordinal));
        Assert.Equal($"/lifts/{await LiftId("deadlift")}", rows[0].GetAttribute("href"));
        Assert.All(rows, r => Assert.NotNull(r.QuerySelector("svg.lift-picto")));
        var previous = page.QuerySelector("main section[aria-labelledby=h-today]")!;
        Assert.True(block.CompareDocumentPosition(previous).HasFlag(AngleSharp.Dom.DocumentPositions.Preceding));
    }

    [Fact]
    public async Task A_first_record_from_a_session_is_shown_as_Premier_PR_with_no_gain()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", Iso(Today)), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", squat.ToString()),
            ("Parts[0].Sets[0].Reps", "1"), ("Parts[0].Sets[0].Load", "100"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        var row = Assert.Single(Block(await (await browser.Get("/")).ReadHtml())!.QuerySelectorAll("ul.list > li > a.row"));

        Assert.Equal("Back squat", row.QuerySelector(".row-title")!.TextContent);
        Assert.Equal("Premier PR", row.QuerySelector(".tag")!.TextContent);
        Assert.Null(row.QuerySelector(".delta-up"));
    }
}
