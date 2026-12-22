using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #893, ADR 0059: « Progrès », the ratios of my records across lifts and my weight under them.
public class ProgressTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly string[] Weights = ["1,25", "1.25", "2,50", "2.50", "80,0", "80.0"];

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Its_tab_is_always_there_and_it_says_what_fills_it_until_a_lift_has_two_records_with_a_ratio()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        // Without any weigh-in, then with records that give no lift two ratios.
        await AssertEmpty(browser);
        await Weigh(browser, "80", "2026-12-03");

        // One record with a ratio per lift, and one without a weigh-in in its 7 days: no lift qualifies.
        await Record(browser, squat, 1, "100", "2026-12-03");
        await Record(browser, squat, 3, "90", "2026-10-01");
        await Record(browser, deadlift, 1, "150", "2026-12-03");
        await AssertEmpty(browser);

        // Any rep counts make two.
        await Record(browser, squat, 5, "80", "2026-12-04");
        var page = await Page(browser, "/prs/progress");
        Assert.Null(page.QuerySelector("main .empty"));
        Assert.Equal("Haltéro", page.QuerySelector("h1")!.TextContent);
        Assert.Single(page.QuerySelectorAll("ul.ratio-series").Take(1));
    }

    private static async Task AssertEmpty(HttpClient browser)
    {
        var page = await Page(browser, "/prs/progress");
        Assert.Equal("Rien à montrer pour l’instant", page.QuerySelector("main .empty h2")!.TextContent);
        Assert.Empty(page.QuerySelectorAll("main section.card"));
        Assert.NotNull((await Page(browser, "/prs")).QuerySelector("nav.anchor-bar a[href='/prs/progress']"));
    }

    [Fact]
    public async Task One_lift_shows_its_ratios_and_the_weight_from_the_first_record_listed_to_the_last()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Weigh(browser, "85,9", "2026-06-12");
        await Weigh(browser, "84,3", "2026-09-18");
        await Record(browser, squat, 1, "120", "2026-09-18");
        await Record(browser, squat, 1, "115", "2026-06-12");
        await Record(browser, squat, 1, "90", "2025-09-05");

        var page = await Page(browser, "/prs/progress");

        var card = page.QuerySelectorAll("section.card")[0];
        Assert.Equal($"/lifts/{squat}", card.QuerySelector("h2 a")!.GetAttribute("href"));
        Assert.NotNull(card.QuerySelector("h2 svg.lift-picto"));
        Assert.Equal(["1RM"], card.QuerySelectorAll("h3").Select(h => h.TextContent));
        // Oldest first; the record without a weigh-in is left out.
        Assert.Equal(
            ["12 juin 2026 · 115 kg 1,34 × ton poids (85,9 kg)", "18 sept. 2026 · 120 kg 1,42 × ton poids (84,3 kg)"],
            card.QuerySelectorAll("ul.ratio-series li").Select(l => Flat(l.TextContent)));
        Assert.DoesNotContain("Meilleur ratio", page.Body!.TextContent, StringComparison.Ordinal);

        var svg = page.QuerySelector("section[aria-labelledby=h-weight] svg.load-chart")!;
        Assert.Equal("Ton poids, moyenne sur 7 jours, du 12 juin 2026 au 18 sept. 2026 : de 85,9 à 84,3 kg, entre 84,3 et 85,9 kg. Un rond par jour de record.", Flat(svg.GetAttribute("aria-label")!));
        Assert.Equal(["Record du 12 juin 2026 : 85,9 kg", "Record du 18 sept. 2026 : 84,3 kg"], svg.QuerySelectorAll("circle title").Select(t => Flat(t.TextContent)));
    }

    [Fact]
    public async Task Several_lifts_come_in_the_order_of_the_board_with_one_series_per_rep_count_and_one_dot_per_day()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        var bench = await LiftId("bench press");
        await Weigh(browser, "80", "2026-11-01");
        await Weigh(browser, "82", "2026-12-01");
        await Record(browser, bench, 5, "80", "2026-12-01");
        await Record(browser, bench, 5, "75", "2026-11-01");
        await Record(browser, deadlift, 5, "140", "2026-12-01");
        await Record(browser, deadlift, 1, "160", "2026-11-01");
        await Record(browser, squat, 3, "100", "2026-12-01");
        await Record(browser, squat, 1, "110", "2026-11-01");
        await Record(browser, squat, 1, "105", "2026-12-01");

        var page = await Page(browser, "/prs/progress");
        var board = await Page(browser, "/prs");

        var cards = page.QuerySelectorAll("section.card").Where(s => s.QuerySelector("ul.ratio-series") is not null).ToList();
        Assert.Equal(board.QuerySelectorAll(".lift-row h3 a").Select(a => a.TextContent), cards.Select(c => c.QuerySelector("h2 a")!.TextContent));
        Assert.Equal(3, cards.Count);
        Assert.Equal(["1RM", "3RM"], cards.Single(c => c.QuerySelector($"a[href='/lifts/{squat}']") is not null).QuerySelectorAll("h3").Select(h => h.TextContent));
        // A record that is not the PR is listed too.
        Assert.Equal(
            ["1 nov. 2026 · 110 kg 1,38 × ton poids (80,0 kg)", "1 déc. 2026 · 105 kg 1,28 × ton poids (82,0 kg)"],
            cards.Single(c => c.QuerySelector($"a[href='/lifts/{squat}']") is not null).QuerySelectorAll("ul.ratio-series")[0].Children.Select(l => Flat(l.TextContent)));
        Assert.Single(page.QuerySelectorAll("svg.load-chart"));
        Assert.Equal(2, page.QuerySelectorAll("svg.load-chart circle").Length);
    }

    [Fact]
    public async Task It_is_hidden_with_the_setting_and_left_out_of_the_copies_of_the_phone()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Weigh(browser, "80", "2026-12-03");
        await Record(browser, squat, 1, "100", "2026-12-03");
        await Record(browser, squat, 1, "105", "2026-12-04");

        var copies = await (await browser.Get("/offline/pages")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("/prs/progress", copies, StringComparison.Ordinal);
        using var copy = new HttpRequestMessage(HttpMethod.Get, new Uri("/prs", UriKind.Relative));
        copy.Headers.Add("Chalker-Copy", "1");
        // The copy of the board keeps the tab, which the setting decides; the page itself is not copied.
        Assert.NotNull((await (await browser.SendAsync(copy, TestContext.Current.CancellationToken)).ReadHtml()).QuerySelector("a[href='/prs/progress']"));

        await browser.Post("/profile/weight?handler=WithPrs", await browser.AntiforgeryToken("/profile/weight"), ("WeightWithPrs", "hide"));
        Assert.Null((await Page(browser, "/prs")).QuerySelector("a[href='/prs/progress']"));
        Assert.Null((await Page(browser, "/lifts")).QuerySelector("a[href='/prs/progress']"));
        Assert.Equal("/prs", (await browser.Get("/prs/progress")).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task No_athlete_sees_the_records_or_the_weight_of_another_and_no_weight_is_logged()
    {
        var a = await _app.SignedInBrowser(StubUser.Member("athlete-a", "Athlete A"));
        var b = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        await Weigh(a, "80", "2026-12-03");
        await Record(a, squat, 1, "100", "2026-12-03");
        await Record(a, squat, 1, "105", "2026-12-04");
        await Record(b, deadlift, 1, "150", "2026-12-03");
        await Record(b, deadlift, 1, "155", "2026-12-04");

        // The weigh-ins of another give B nothing.
        Assert.Empty((await Page(b, "/prs/progress")).QuerySelectorAll("main section.card"));

        await Weigh(b, "60", "2026-12-03");
        var page = await Page(b, "/prs/progress");
        Assert.Equal([$"/lifts/{deadlift}"], page.QuerySelectorAll("section.card h2 a").Select(x => x.GetAttribute("href")));
        Assert.DoesNotContain("80,0 kg", Flat(page.Body!.TextContent), StringComparison.Ordinal);
        Assert.Contains("2,50 × ton poids", Flat(page.Body!.TextContent), StringComparison.Ordinal);
        await Page(a, "/prs/progress");
        Assert.DoesNotContain(_app.Logs.Lines, l => Weights.Any(w => l.Contains($" {w} ", StringComparison.Ordinal)) || l.Contains("ton poids", StringComparison.Ordinal));
    }

    private static string Flat(string text) => string.Join(' ', text.Replace("\u00a0", " ", StringComparison.Ordinal).Replace("\u202f", " ", StringComparison.Ordinal).Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries));

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path)
    {
        var response = await browser.Get(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadHtml();
    }

    private static async Task Weigh(HttpClient browser, string weight, string date)
    {
        var saved = await browser.Post("/profile/weight/new", await browser.AntiforgeryToken("/profile/weight/new"), ("Weight", weight), ("Date", date));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
    }

    private static async Task Record(HttpClient browser, Guid lift, int reps, string load, string date)
    {
        var response = await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", lift.ToString()), ("Reps", reps.ToString(CultureInfo.InvariantCulture)), ("Load", load), ("Date", date), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }
}
