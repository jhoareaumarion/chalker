using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.BodyMap;
using Chalker.Web.Data;
using Chalker.Web.LiftPictograms;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #35: my current 1RM, 3RM and 5RM per lift, grouped by family.
public class PrBoardTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Without_records_I_see_an_empty_state_with_a_record_action()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Board(browser);

        Assert.Empty(page.QuerySelectorAll(".lift-group"));
        Assert.Equal("Aucun max enregistré", page.QuerySelector(".empty h2")!.TextContent);
        Assert.Equal("/prs/new", page.QuerySelector(".empty a.btn")!.GetAttribute("href"));
    }

    [Fact]
    public async Task One_row_per_lift_with_records_showing_the_heaviest_load_and_its_date_or_a_dash()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "100", "2026-03-01");
        await Record(browser, "back squat", 1, "105", "2026-11-14");
        await Record(browser, "back squat", 5, "87,5", "2026-09-18");

        var page = await Board(browser);

        var row = Assert.Single(page.QuerySelectorAll(".lift-row"));
        Assert.Equal("Back squat", row.QuerySelector("a.stretched")!.TextContent);
        Assert.Equal(["1RM 105 kg 14/11/2026", "3RM -aucun record", "5RM 87,5 kg 18/09/2026"], Cells(row));
        Assert.Equal("-", row.QuerySelector(".pr-cell.is-empty [aria-hidden=true]")!.TextContent);
    }

    // #154: with records, the record action sits in the bar above the tab bar, as on the session list.
    [Fact]
    public async Task With_records_the_record_action_is_in_the_bar_above_the_tabs()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "100", "2026-03-01");

        var action = Assert.Single((await Board(browser)).QuerySelectorAll("main .actionbar.actionbar-above-tabs a.btn-primary"));

        Assert.Equal("/prs/new", action.GetAttribute("href"));
        Assert.Equal("Enregistrer un max", action.TextContent.Trim());
    }

    [Fact]
    public async Task With_two_records_of_the_same_heaviest_load_the_earlier_date_is_shown()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "deadlift", 3, "120", "2026-11-06");
        await Record(browser, "deadlift", 3, "120", "2026-04-02");

        var row = Assert.Single((await Board(browser)).QuerySelectorAll(".lift-row"));

        Assert.Equal("3RM 120 kg 02/04/2026", Cells(row)[1]);
    }

    [Fact]
    public async Task Lifts_are_grouped_by_family_in_the_fixed_order_then_by_name_and_added_lifts_go_last()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var zercher = await AddedLift("Zercher squat");
        foreach (var lift in new[] { "snatch", "thruster", "bench press", "back squat", "strict press", "deadlift" })
        {
            await Record(browser, lift, 1, "50", "2026-06-01");
        }

        await Post(browser, zercher, 1, "80", "2026-06-01");

        var groups = (await Board(browser)).QuerySelectorAll(".lift-group").ToList();

        Assert.Equal(["Squat", "Deadlift", "Press", "Snatch", "Autres lifts"], groups.Select(g => g.QuerySelector("h2")!.TextContent));
        Assert.Equal(["Back squat", "Thruster"], groups[0].QuerySelectorAll("a.stretched").Select(a => a.TextContent));
        Assert.Equal(["Bench press", "Strict press"], groups[2].QuerySelectorAll("a.stretched").Select(a => a.TextContent));
        Assert.Equal(["Zercher squat"], groups[4].QuerySelectorAll("a.stretched").Select(a => a.TextContent));
    }

    [Fact]
    public async Task A_catalogue_lift_row_starts_with_its_decorative_pictogram_and_an_added_lift_has_none()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        // Named like a seeded lift's future entry, but added by an athlete: still no pictogram.
        var added = await AddedLift("Zercher squat");
        await Post(browser, added, 1, "80", "2026-06-01");
        await Record(browser, "back squat", 1, "100", "2026-06-01");
        await Record(browser, "bench press", 1, "60", "2026-06-01");

        var page = await Board(browser);
        var rows = page.QuerySelectorAll(".lift-row").ToDictionary(r => r.QuerySelector("a.stretched")!.TextContent);

        var squat = rows["Back squat"].QuerySelector("h3 > svg.lift-picto")!;
        Assert.Same(squat, rows["Back squat"].QuerySelector("h3")!.FirstElementChild);
        Assert.Equal("true", squat.GetAttribute("aria-hidden"));
        Assert.NotEqual(squat.InnerHtml, rows["Bench press"].QuerySelector("svg.lift-picto")!.InnerHtml);
        Assert.Null(rows["Zercher squat"].QuerySelector("svg.lift-picto"));
        Assert.Empty(page.QuerySelectorAll("svg.bodymap, svg.bm-defs"));
        Assert.Empty(page.QuerySelectorAll(".lift-picto [style]"));
    }

    [Fact]
    public void Every_catalogue_lift_has_a_pictogram()
    {
        var catalogue = _app.Services.GetRequiredService<MovementCatalogue>();

        Assert.All(catalogue.All.Where(m => m.IsLift), m => Assert.NotNull(LiftPictogram.Render(BodyMapMarkup.Slug(m.Name))));
    }

    [Fact]
    public async Task Each_row_opens_the_lift_page()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "clean", 1, "80", "2026-06-01");

        var href = (await Board(browser)).QuerySelector(".lift-row a.stretched")!.GetAttribute("href")!;

        Assert.Equal($"/lifts/{await LiftId("clean")}", href);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get(href)).StatusCode);
    }

    [Fact]
    public async Task The_board_shows_only_my_own_PRs()
    {
        var athleteA = await _app.SignedInBrowser(StubUser.Member("athlete-a", "A"));
        await Record(athleteA, "snatch", 1, "70", "2026-06-01");
        var athleteB = await _app.SignedInBrowser(StubUser.Member("athlete-b", "B"));

        Assert.Empty((await Board(athleteB)).QuerySelectorAll(".lift-row"));
    }

    [Fact]
    public async Task The_PRs_entry_of_the_navigation_opens_the_board()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Board(browser);

        Assert.Equal("/prs", page.QuerySelector(".mainnav a[aria-current=page]")!.GetAttribute("href"));
    }

    [Fact]
    public void The_map_shipped_with_the_app_is_the_design_system_drawing()
    {
        var root = RepositoryRoot();
        Assert.Equal(
            File.ReadAllText(Path.Combine(root, "docs", "ui-design", "design-system", "assets", "body-map.svg")),
            File.ReadAllText(Path.Combine(root, "src", "Chalker.Web", "BodyMap", "body-map.svg")));
    }

    [Fact]
    public void The_pictograms_shipped_with_the_app_are_the_design_system_drawings()
    {
        var root = RepositoryRoot();
        Assert.Equal(
            File.ReadAllText(Path.Combine(root, "docs", "ui-design", "design-system", "assets", "lift-pictograms.svg")),
            File.ReadAllText(Path.Combine(root, "src", "Chalker.Web", "LiftPictograms", "lift-pictograms.svg")));
    }

    private static List<string> Cells(IElement row) =>
        [.. row.QuerySelectorAll(".pr-cell").Select(c => string.Join(" ", c.Children.Select(d => d.TextContent)))];

    private static async Task<IHtmlDocument> Board(HttpClient browser)
    {
        var response = await browser.Get("/prs");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private async Task Record(HttpClient browser, string liftKey, int reps, string load, string date) =>
        await Post(browser, await LiftId(liftKey), reps, load, date);

    private static async Task Post(HttpClient browser, Guid lift, int reps, string load, string date)
    {
        var token = await browser.AntiforgeryToken("/prs/new");
        var response = await browser.Post("/prs/new", token, ("Lift", lift.ToString()), ("Reps", reps.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("Load", load), ("Date", date));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    /// <summary>A lift as #27 will add it: created by an athlete.</summary>
    private async Task<Guid> AddedLift(string name)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var author = await db.Athletes.Select(a => a.Id).FirstAsync(TestContext.Current.CancellationToken);
        var id = Guid.CreateVersion7();
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO movements (id, name, name_key, is_lift, created_by_athlete_id, created_at) VALUES ({id}, {name}, {name.ToLowerInvariant()}, true, {author}, now())",
            TestContext.Current.CancellationToken);
        return id;
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "Chalker.slnx")))
        {
            directory = directory.Parent;
        }

        return directory.FullName;
    }
}
