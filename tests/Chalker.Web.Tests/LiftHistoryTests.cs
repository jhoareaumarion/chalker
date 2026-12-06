using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #36: the history of my records for a lift, and the muscles it works.
public class LiftHistoryTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_example_of_the_story_is_ordered_marked_and_gained_as_written()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100", "2026-03-01");
        await Record(browser, squat, 1, "95", "2026-04-01");
        await Record(browser, squat, 1, "105", "2026-05-01");
        await Record(browser, squat, 1, "105", "2026-06-01");

        Assert.Equal(
            ["105 kg|PR actuel|+5 kg|1 mai 2026", "105 kg|||1 juin 2026", "100 kg|Ancien PR||1 mars 2026", "95 kg|||1 avr. 2026"],
            Rows(await Page(browser, $"/lifts/{squat}?reps=1")));

        await Record(browser, squat, 1, "102", "2026-03-15");

        Assert.Equal(
            ["105 kg|PR actuel|+3 kg|1 mai 2026", "105 kg|||1 juin 2026", "102 kg|Ancien PR|+2 kg|15 mars 2026", "100 kg|Ancien PR||1 mars 2026", "95 kg|||1 avr. 2026"],
            Rows(await Page(browser, $"/lifts/{squat}?reps=1")));
    }

    [Fact]
    public async Task Two_records_on_the_same_date_are_taken_in_the_order_I_entered_them()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100", "2026-03-01");
        await Record(browser, squat, 1, "110", "2026-03-01");

        Assert.Equal(
            ["110 kg|PR actuel|+10 kg|1 mars 2026", "100 kg|Ancien PR||1 mars 2026"],
            Rows(await Page(browser, $"/lifts/{squat}?reps=1")));
    }

    [Fact]
    public async Task I_switch_between_1RM_3RM_and_5RM_and_each_record_shows_its_note()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100", "2026-03-01");
        await Record(browser, squat, 3, "90", "2026-03-02", "Barre basse");

        var oneRm = await Page(browser, $"/lifts/{squat}");
        Assert.Equal(["1RM", "3RM", "5RM"], oneRm.QuerySelectorAll("nav .tabs a").Select(a => a.TextContent));
        Assert.Equal("1RM", oneRm.QuerySelector("nav .tabs a[aria-current=page]")!.TextContent);
        Assert.Equal(["100 kg|PR actuel||1 mars 2026"], Rows(oneRm));

        var threeRm = await Page(browser, oneRm.QuerySelectorAll("nav .tabs a")[1].GetAttribute("href")!);
        Assert.Equal(["90 kg|PR actuel||2 mars 2026"], Rows(threeRm));
        Assert.Equal("Barre basse", threeRm.QuerySelector(".record-note")!.TextContent);
        Assert.Equal("PR actuel : 90 kg, le 2 mars 2026", threeRm.QuerySelector("p:has(> strong.num)")!.TextContent);

        var fiveRm = await Page(browser, $"/lifts/{squat}?reps=5");
        Assert.Empty(fiveRm.QuerySelectorAll(".record"));
        Assert.Equal("Aucun record en 5RM pour ce lift.", fiveRm.QuerySelector("nav + p")!.TextContent);
    }

    [Fact]
    public async Task After_a_save_the_history_opens_on_the_saved_rep_count()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");

        var saved = await Record(browser, squat, 5, "80", "2026-03-01");

        var page = await Page(browser, saved.Headers.Location!.OriginalString);
        Assert.Equal("5RM", page.QuerySelector("nav .tabs a[aria-current=page]")!.TextContent);
        Assert.Equal(["80 kg|PR actuel||1 mars 2026"], Rows(page));
    }

    [Fact]
    public async Task A_catalogue_lift_shows_its_muscle_card_above_the_history()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, $"/lifts/{await LiftId("back squat")}");

        var card = page.QuerySelector("section.lift-anatomy")!;
        Assert.True(card.CompareDocumentPosition(page.QuerySelector("nav:has(.tabs)")!).HasFlag(AngleSharp.Dom.DocumentPositions.Following));
        Assert.Equal("Muscles sollicités", card.QuerySelector("h2")!.TextContent);
        Assert.Equal("true", card.QuerySelector("svg.bodymap")!.GetAttribute("aria-hidden"));
        Assert.Equal(
            ["Principaux: Quadriceps, fessiers", "Secondaires: Ischio-jambiers, lombaires", "En soutien: Mollets, abdominaux"],
            card.QuerySelectorAll(".muscle-levels > div").Select(d => $"{d.QuerySelector("dt")!.TextContent}: {d.QuerySelector("dd")!.TextContent}"));
        Assert.Equal(["heat heat-3", "heat heat-2", "heat heat-1"], card.QuerySelectorAll(".muscle-levels dt span").Select(s => s.ClassName));
        Assert.Equal("Indicatif, d'après des études d'électromyographie.", card.QuerySelector(".lift-anatomy-body > p:last-child")!.TextContent);
    }

    [Fact]
    public async Task A_level_with_no_muscle_is_left_out()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, $"/lifts/{await LiftId("snatch")}");

        Assert.Equal(["Principaux", "Secondaires"], page.QuerySelectorAll(".muscle-levels dt").Select(d => d.TextContent));
    }

    [Fact]
    public async Task A_lift_athletes_added_has_no_muscle_card()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        Guid id;
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            var author = await db.Athletes.Select(a => a.Id).FirstAsync(TestContext.Current.CancellationToken);
            id = Guid.CreateVersion7();
            // Named like a seeded lift's key would be, to show that only the creator decides.
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO movements (id, name, name_key, is_lift, created_by_athlete_id, created_at) VALUES ({id}, {"Zercher squat"}, {"zercher squat"}, true, {author}, now())",
                TestContext.Current.CancellationToken);
        }

        var page = await Page(browser, $"/lifts/{id}");

        Assert.Null(page.QuerySelector(".lift-anatomy"));
        Assert.Null(page.QuerySelector("svg.bodymap"));
    }

    [Fact]
    public async Task The_history_shows_only_my_own_records()
    {
        var squat = await LiftId("back squat");
        var athleteA = await _app.SignedInBrowser(StubUser.Member("athlete-a", "A"));
        await Record(athleteA, squat, 1, "200", "2026-03-01");
        var athleteB = await _app.SignedInBrowser(StubUser.Member("athlete-b", "B"));

        Assert.Empty((await Page(athleteB, $"/lifts/{squat}")).QuerySelectorAll(".record"));
    }

    /// <summary>Each record as "load|mark|gain|date".</summary>
    private static List<string> Rows(IHtmlDocument page) =>
    [
        .. page.QuerySelectorAll("li.record").Select(r =>
        {
            var load = r.QuerySelector(".record-load")!;
            var mark = load.QuerySelector(".tag")?.TextContent.Trim() ?? "";
            var gain = load.QuerySelector(".gain")?.TextContent ?? "";
            var text = load.ChildNodes.First().TextContent.Trim();
            return $"{text}|{mark}|{gain}|{r.QuerySelector(".nowrap")!.TextContent}";
        }),
    ];

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private static async Task<HttpResponseMessage> Record(HttpClient browser, Guid lift, int reps, string load, string date, string note = "")
    {
        var token = await browser.AntiforgeryToken("/prs/new");
        var response = await browser.Post("/prs/new", token, ("Lift", lift.ToString()), ("Reps", reps.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("Load", load), ("Date", date), ("Note", note));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response;
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }
}
