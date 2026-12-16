using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Pages.Sessions;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #43: log strength work in a session.
public class StrengthPartTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Choosing_strength_offers_the_lifts_one_set_and_a_note_and_no_workout_text()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Action", "mv-open-1")]);

        Assert.Equal("strength", page.PartTypes().First());
        Assert.Equal(25, page.QuerySelectorAll("#partie-1 .if-strength select#p1-lift option").Length);
        Assert.Single(page.QuerySelectorAll("#partie-1 .if-strength table.sets tbody tr"));
        Assert.NotNull(page.QuerySelector("button[data-act=rmset][disabled]"));
        Assert.Equal("300", page.QuerySelector("textarea#p1-note")!.GetAttribute("maxlength"));
        // The workout text belongs to the other types: CSS hides it for Strength, and the server ignores it.
        Assert.Null(page.QuerySelector(".if-strength textarea#p1-desc"));
        Assert.NotNull(page.QuerySelector(".if-text textarea#p1-desc"));
    }

    [Fact]
    public async Task The_saved_part_shows_the_lift_and_grouped_sets()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");

        var response = await Save(browser, [
            ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lift", squat.ToString()),
            ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "100"),
            ("Parts[0].Sets[1].Reps", "5"), ("Parts[0].Sets[1].Load", "100"),
            ("Parts[0].Sets[2].Reps", "5"), ("Parts[0].Sets[2].Load", "100"),
            ("Parts[0].Sets[3].Reps", "3"), ("Parts[0].Sets[3].Load", "110"),
            ("Parts[0].Note", "Tempo contrôlé")]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var detail = await (await browser.Get(response.Headers.Location!.OriginalString)).ReadHtml();
        var part = detail.QuerySelector("main .session-fold-body > section:not(.lift-anatomy)")!;
        Assert.Equal("Force 10′", part.QuerySelector("h3.session-fold-part")!.TextContent);
        Assert.Equal("Back squat", part.QuerySelector("h4.lift-name")!.TextContent);
        Assert.Equal(["3 × 5 @ 100 kg", "1 × 3 @ 110 kg"], part.QuerySelectorAll("ol.sets-view li").Select(SetText));
        Assert.Equal("Note : Tempo contrôlé", part.QuerySelector("p.muted")!.TextContent);
        Assert.Null(part.QuerySelector(".movement-lines"));
        var line = Assert.Single((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .session-fold-lines .part-tiles"));
        Assert.Equal("Force 10′", line.Closest("li.card")!.QuerySelector("summary h2")!.FirstChild!.TextContent);
        Assert.Null(line.QuerySelector(".parts-summary-score"));
        // #545: the heaviest set of each rep count is a first record.
        Assert.Equal(2, await Count("rep_max_records"));
        Assert.Equal(4, await Count("strength_sets"));
    }

    [Fact]
    public async Task A_single_set_of_one_rep_reads_1_x_1_and_a_decimal_load_has_a_comma()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var snatch = await LiftId("snatch");

        var response = await Save(browser, [("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lift", snatch.ToString()), ("Parts[0].Sets[0].Reps", "1"), ("Parts[0].Sets[0].Load", "62.5")]);

        var detail = await (await browser.Get(response.Headers.Location!.OriginalString)).ReadHtml();
        Assert.Equal(["1 × 1 @ 62,5 kg"], detail.QuerySelectorAll("main ol.sets-view li").Select(SetText));
    }

    [Fact]
    public async Task An_unknown_lift_and_invalid_sets_are_refused_on_their_fields()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Save(browser, [("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lift", Guid.NewGuid().ToString()), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "80"), ("Parts[0].Sets[1].Reps", "0"), ("Parts[0].Sets[1].Load", "600")]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal(["#p1-lift", "#p1-s2-reps", "#p1-s2-load"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Les reps sont un nombre entier, de 1 à 100.", page.QuerySelector("#p1-s2-reps-err")!.TextContent);
        Assert.Equal("La charge va de 0 à 500 kg.", page.QuerySelector("#p1-s2-load-err")!.TextContent);
        Assert.Equal(0, await Count("sessions"));
    }

    [Fact]
    public async Task Another_athletes_sets_are_isolated_like_the_session() =>
        await _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            var squat = await LiftId("back squat");
            var saved = (await Save(athleteA, [("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lift", squat.ToString()), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "80")])).Headers.Location!.OriginalString;
            return new IsolationCase(
                [(HttpMethod.Get, Html.EditPath(saved))],
                async owner => Assert.Equal(["1 × 5 @ 80 kg"], (await (await owner.Get(saved)).ReadHtml()).QuerySelectorAll("main ol.sets-view li").Select(SetText)));
        });

    // #103: several lifts with their own sets, a required cap, the heaviest load of each lift as the score.
    [Fact]
    public async Task A_force_part_holds_several_lifts_a_required_cap_and_scores_the_heaviest_of_each()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var front = await LiftId("front squat");

        var noCap = await Post(browser, [("Parts[0].Type", "strength"), ("Parts[0].Lifts[0]", squat.ToString()), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "80")]);
        Assert.Equal("Indique le time cap.", noCap.QuerySelector("#p1-fcap-err")!.TextContent);

        var response = await Save(browser, [
            ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lifts[0]", squat.ToString()), ("Parts[0].Lifts[1]", front.ToString()),
            ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "80"), ("Parts[0].Sets[0].Lift", "0"),
            ("Parts[0].Sets[1].Reps", "3"), ("Parts[0].Sets[1].Load", "90"), ("Parts[0].Sets[1].Lift", "0"),
            ("Parts[0].Sets[2].Reps", "3"), ("Parts[0].Sets[2].Load", "70"), ("Parts[0].Sets[2].Lift", "1")]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var line = Assert.Single((await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .session-fold-lines .part-tiles"));
        Assert.Null(line.QuerySelector(".parts-summary-score"));
        var edit = await (await browser.Get(Html.EditPath(response.Headers.Location!.OriginalString))).ReadHtml();
        Assert.Equal(front.ToString(), edit.QuerySelector("select#p1-lift2 option[selected]")!.GetAttribute("value"));
        Assert.Equal("10", edit.QuerySelector("#p1-fcap-min")!.GetAttribute("value"));
    }

    // #142, ADR 0020 and 0021: the 1RM on the session's date next to each lift, and a pill per set group.
    [Fact]
    public async Task Each_set_shows_its_percentage_of_the_1rm_on_the_sessions_date_and_its_effort_zone()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var front = await LiftId("front squat");
        var powerClean = await LiftId("power clean");
        var press = await LiftId("strict press");
        await Record(browser, squat, 1, "140", "2026-11-01");
        await Record(browser, squat, 1, "200", "2026-12-04"); // after the session: does not count
        await Record(browser, front, 3, "112", "2026-11-01");
        await Record(browser, await LiftId("clean"), 1, "100", "2026-11-01");

        var response = await Save(browser, [
            ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"),
            ("Parts[0].Lifts[0]", squat.ToString()), ("Parts[0].Lifts[1]", front.ToString()), ("Parts[0].Lifts[2]", powerClean.ToString()), ("Parts[0].Lifts[3]", press.ToString()),
            ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "100"), ("Parts[0].Sets[0].Lift", "0"),
            ("Parts[0].Sets[1].Reps", "20"), ("Parts[0].Sets[1].Load", "140"), ("Parts[0].Sets[1].Lift", "0"),
            ("Parts[0].Sets[2].Reps", "3"), ("Parts[0].Sets[2].Load", "80"), ("Parts[0].Sets[2].Lift", "1"),
            ("Parts[0].Sets[3].Reps", "2"), ("Parts[0].Sets[3].Load", "80"), ("Parts[0].Sets[3].Lift", "2"),
            ("Parts[0].Sets[4].Reps", "6"), ("Parts[0].Sets[4].Load", "40"), ("Parts[0].Sets[4].Lift", "3")]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var part = (await (await browser.Get(response.Headers.Location!.OriginalString)).ReadHtml()).QuerySelector("main .session-fold-body > section:not(.lift-anatomy)")!;
        Assert.Equal(["Back squat", "Front squat", "Power clean", "Strict press"], part.QuerySelectorAll(".lift-head h4.lift-name").Select(h => h.TextContent));
        // Recorded; 3RM 112 × 1.1 = 123.2, shown to 0.5 kg; converted from the clean, 100 × 0.85; none for the press.
        Assert.Equal(["1RM 140 kg", "1RM ≈\u00a0estimé à 123 kg (3RM)", "1RM ≈\u00a0estimé à 85 kg (1RM Clean)"], part.QuerySelectorAll(".lift-max").Select(p => p.TextContent));
        Assert.Equal(
            [
                ("effort effort-reserve", "70", "71 % du 1RM, de la marge"),
                ("effort effort-beyond", "100", "100 % du 1RM, au-delà du max"),
                ("effort effort-reserve", "65", "65 % du 1RM, de la marge"),
                ("effort effort-near", "95", "94 % du 1RM, proche du max"),
            ],
            part.QuerySelectorAll("li.set-row .effort").Select(e => (e.ClassName, e.GetAttribute("data-fill"), e.GetAttribute("aria-label"))));
        var rows = part.QuerySelectorAll("ol.sets-view li");
        Assert.Equal("1 × 6 @ 40 kg", rows[^1].TextContent);
        Assert.Null(rows[^1].QuerySelector(".effort"));
    }

    [Fact]
    public async Task A_loaded_lift_of_a_movement_line_shows_the_1rm_and_its_effort()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "85", "2026-11-01");

        var response = await Save(browser, [
            ("Parts[0].Type", "for_time"), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "10"), ("Parts[0].TimeSec", "0"),
            ("Parts[0].Movements[0]", squat.ToString()), ("Parts[0].Reps[0]", "12"),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "50"),
            ("Parts[1].Type", "amrap"), ("Parts[1].DurationMin", "12"), ("Parts[1].Rounds", "5"),
            ("Parts[1].Movements[0]", squat.ToString()), ("Parts[1].Reps[0]", "3"),
            ("Parts[1].Qty[0].Line", "0"), ("Parts[1].Qty[0].Unit", "kg"), ("Parts[1].Qty[0].Value", "85")]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var lines = (await (await browser.Get(response.Headers.Location!.OriginalString)).ReadHtml()).QuerySelectorAll("main .movement-lines > li:not(.wod-line)");
        Assert.Equal("100 % du 1RM, au-delà du max", lines[1].QuerySelector(".effort")!.GetAttribute("aria-label"));
        var line = lines[0];
        Assert.Equal("12 Back squat – 50 kg", line.QuerySelector(".set-row > span")!.TextContent);
        Assert.Equal("#fig-back-squat", line.QuerySelector("svg.lift-picto use")!.GetAttribute("href"));
        Assert.Equal("1RM 85 kg", line.QuerySelector(".lift-max")!.TextContent);
        Assert.Equal("59 % du 1RM, de la marge", line.QuerySelector(".effort")!.GetAttribute("aria-label"));
    }

    // #402: the closed card draws a tile per movement, its figure once for the page, and the effort of the heaviest set.
    [Fact]
    public async Task The_closed_card_shows_a_tile_per_lift_with_the_effort_of_its_heaviest_set()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var front = await LiftId("front squat");
        await Record(browser, squat, 1, "140", "2026-11-01");
        var token = await browser.AntiforgeryToken("/sessions/new");
        await browser.Post("/sessions/new", token,
            ("Date", "2026-12-03"), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lifts[0]", squat.ToString()), ("Parts[0].Lifts[1]", front.ToString()),
            ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "100"), ("Parts[0].Sets[0].Lift", "0"),
            ("Parts[0].Sets[1].Reps", "3"), ("Parts[0].Sets[1].Load", "120"), ("Parts[0].Sets[1].Lift", "0"),
            ("Parts[0].Sets[2].Reps", "2"), ("Parts[0].Sets[2].Load", "80"), ("Parts[0].Sets[2].Lift", "1"));
        await browser.Post("/sessions/new", token,
            ("Date", "2026-12-02"), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lifts[0]", squat.ToString()),
            ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "90"), ("Parts[0].Sets[0].Lift", "0"));

        var page = await (await browser.Get("/sessions")).ReadHtml();

        // The newest card first: the heaviest set of the squat is 3 × 120 kg, 86 % of 140, with margin.
        var tiles = page.QuerySelectorAll("main li.session-fold")[0].QuerySelectorAll(".tile").ToList();
        Assert.Equal(["Back squat", "Front squat"], tiles.Select(t => t.QuerySelector(".tile-name")!.TextContent));
        Assert.Equal("#fig-back-squat", tiles[0].QuerySelector("svg.lift-picto use")!.GetAttribute("href"));
        Assert.Equal("1 × 3", tiles[0].QuerySelector(".tile-scheme")!.TextContent);
        Assert.Equal("86 % du 1RM, de la marge", tiles[0].QuerySelector(".effort")!.GetAttribute("aria-label"));
        Assert.Equal("85", tiles[0].QuerySelector(".effort")!.GetAttribute("data-fill"));
        // No 1RM for the front squat: a tile without a pill, with the figure of its own.
        Assert.Null(tiles[1].QuerySelector(".effort"));
        Assert.Equal("#fig-front-squat", tiles[1].QuerySelector("svg.lift-picto use")!.GetAttribute("href"));
        // The squat is on both cards, its figure drawn once for the page.
        Assert.Equal(2, page.QuerySelectorAll("main .tile svg use[href='#fig-back-squat']").Length);
        Assert.Single(page.QuerySelectorAll("[data-figure-defs] symbol#fig-back-squat"));
    }

    // #402: a movement line of a WOD has its tile too: reps, and the effort when it is a loaded lift.
    [Fact]
    public async Task A_wod_movement_has_a_tile_with_its_reps_and_the_effort_of_a_loaded_lift()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var pullUp = await LiftId("pull-up");
        await Record(browser, squat, 1, "85", "2026-11-01");

        await Save(browser, [
            ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"),
            ("Parts[0].Movements[0]", pullUp.ToString()), ("Parts[0].Reps[0]", "10"),
            ("Parts[0].Movements[1]", squat.ToString()), ("Parts[0].Reps[1]", "3"),
            ("Parts[0].Qty[0].Line", "1"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "85")]);

        var tiles = (await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("main .session-fold-lines .tile").ToList();

        Assert.Equal([("Pull-up", "10"), ("Back squat", "3")], tiles.Select(t => (t.QuerySelector(".tile-name")!.TextContent, t.QuerySelector(".tile-scheme")!.TextContent)));
        Assert.Null(tiles[0].QuerySelector(".effort"));
        Assert.Equal("100 % du 1RM, au-delà du max", tiles[1].QuerySelector(".effort")!.GetAttribute("aria-label"));
    }

    /// <summary>A set as written, without its PR mark and effort pill (#545: a first set is now a PR).</summary>
    private static string SetText(AngleSharp.Dom.IElement item)
    {
        var copy = (AngleSharp.Dom.IElement)item.Clone(true);
        foreach (var extra in copy.QuerySelectorAll(".tag-pr, .effort").ToList())
        {
            extra.Remove();
        }

        return copy.TextContent.Trim();
    }

    private static async Task Record(HttpClient browser, Guid lift, int reps, string load, string date)
    {
        var token = await browser.AntiforgeryToken("/prs/new");
        var response = await browser.Post("/prs/new", token, ("Lift", lift.ToString()), ("Reps", reps.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("Load", load), ("Date", date), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task<IHtmlDocument> Post(HttpClient browser, (string, string)[] fields) => await (await Save(browser, fields)).ReadHtml();

    private static async Task<HttpResponseMessage> Save(HttpClient browser, (string, string)[] fields)
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await browser.Post("/sessions/new", token, [("Date", "2026-12-03"), .. fields]);
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<int> Count(string table)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var sql = table switch
        {
            "sessions" => "SELECT count(*)::int AS \"Value\" FROM sessions",
            "strength_sets" => "SELECT count(*)::int AS \"Value\" FROM strength_sets",
            _ => "SELECT count(*)::int AS \"Value\" FROM rep_max_records",
        };
        return await db.Database.SqlQueryRaw<int>(sql).SingleAsync(TestContext.Current.CancellationToken);
    }
}
