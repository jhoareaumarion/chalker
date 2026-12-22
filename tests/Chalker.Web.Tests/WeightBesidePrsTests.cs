using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #890, ADR 0059: my records against my weight, on the lift page and after a PR, and the setting that hides it.
public class WeightBesidePrsTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Ratio = "× ton poids";

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task Each_record_with_a_weight_shows_its_ratio_the_best_one_is_named_and_the_curve_follows()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Weigh(browser, "84,5", "2026-11-14");
        await Weigh(browser, "79", "2026-06-17");
        await Weigh(browser, "80,6", "2026-03-07");
        await Record(browser, squat, 1, "105", "2026-11-14");
        await Record(browser, squat, 1, "102,5", "2026-06-20");
        await Record(browser, squat, 1, "100", "2026-03-07");
        await Record(browser, squat, 1, "90", "2025-09-05");

        var page = await Page(browser, $"/lifts/{squat}?reps=1");

        // 105 / 84.5, 102.5 / 79 (weighed 3 days before, in the window), 100 / 80.6; none without a weigh-in in 7 days.
        Assert.Equal(
            ["105 kg|1,24 × ton poids (84,5 kg)", "102,5 kg|1,30 × ton poids (79,0 kg)", "100 kg|1,24 × ton poids (80,6 kg)", "90 kg|"],
            page.QuerySelectorAll("li.record").Select(r => $"{r.QuerySelector(".record-load")!.ChildNodes.First().TextContent.Trim()}|{Flat(r.QuerySelector(".record-ratio")?.TextContent ?? "")}"));
        Assert.Equal("Meilleur ratio : 1,30 × ton poids, 102,5 kg le 20 juin 2026", Flat(page.QuerySelectorAll("main p").Single(p => p.TextContent.StartsWith("Meilleur ratio", StringComparison.Ordinal)).TextContent));
        Assert.Equal(["Meilleur ratio"], page.QuerySelectorAll("li.record").SelectMany(r => r.QuerySelectorAll(".record-load .tag")).Select(t => t.TextContent).Where(t => t.Contains("ratio", StringComparison.Ordinal)));
        Assert.Contains("ratio", page.QuerySelectorAll("li.record")[1].QuerySelector(".record-load")!.TextContent, StringComparison.Ordinal);
        Assert.EndsWith("« × ton poids » : la charge divisée par ton poids moyen des 7 jours qui finissent le jour du record.", Flat(page.QuerySelectorAll("main p.muted.small").Single(p => p.TextContent.StartsWith("Du plus lourd", StringComparison.Ordinal)).TextContent), StringComparison.Ordinal);

        var chart = page.QuerySelector("section[aria-labelledby=h-weight]")!;
        Assert.Equal("Ton poids, moyenne sur 7 jours", chart.QuerySelector("h2")!.TextContent);
        var svg = chart.QuerySelector("svg.load-chart")!;
        Assert.StartsWith("Ton poids, moyenne sur 7 jours, du ", svg.GetAttribute("aria-label"), StringComparison.Ordinal);
        Assert.Contains(": de 79,0 à 84,5 kg. Un rond par record.", Flat(svg.GetAttribute("aria-label")!), StringComparison.Ordinal);
        Assert.Equal(["105 kg, le 14 nov. 2026", "102,5 kg, le 20 juin 2026", "100 kg, le 7 mars 2026"], svg.QuerySelectorAll("circle title").Select(t => t.TextContent));
        Assert.NotEmpty(svg.QuerySelectorAll("polyline.lc-line"));
        Assert.Equal("Un rond par record. Le 5 sept. 2025 n'a pas de pesée dans les 7 jours : pas de ratio.", Flat(chart.QuerySelector("p")!.TextContent));
    }

    [Fact]
    public async Task The_best_ratio_is_not_named_when_it_is_the_PR_s()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Weigh(browser, "80", "2026-11-14");
        await Record(browser, squat, 1, "105", "2026-11-14");
        await Record(browser, squat, 1, "100", "2026-11-16");

        var page = await Page(browser, $"/lifts/{squat}?reps=1");

        Assert.DoesNotContain(page.QuerySelectorAll("main p, .tag"), p => p.TextContent.Contains("Meilleur ratio", StringComparison.Ordinal));
        Assert.Equal(2, page.QuerySelectorAll(".record-ratio").Length);
    }

    [Fact]
    public async Task A_new_PR_whose_day_has_a_weight_says_its_ratio_and_another_record_does_not()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Weigh(browser, "84", "2026-12-01");
        await Weigh(browser, "84,2", "2026-12-02");

        var pr = await Page(browser, (await Record(browser, squat, 3, "97,5", "2026-12-02")).Headers.Location!.OriginalString);
        var alert = pr.QuerySelector(".alert-pr")!;
        // 97.5 / 84.1.
        Assert.Equal("Soit 1,16 × ton poids (84,1 kg sur 7 jours).", Flat(alert.QuerySelectorAll("p")[^1].TextContent));

        var notPr = await Page(browser, (await Record(browser, squat, 3, "90", "2026-12-02")).Headers.Location!.OriginalString);
        Assert.DoesNotContain(Ratio, notPr.QuerySelector(".alert")!.TextContent, StringComparison.Ordinal);

        // Without a weigh-in in its window, a new PR says nothing of the weight.
        var alone = await Page(browser, (await Record(browser, squat, 5, "80", "2026-10-01")).Headers.Location!.OriginalString);
        Assert.DoesNotContain(Ratio, alone.QuerySelector(".alert-pr")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_automatic_PR_says_its_ratio_but_not_when_its_session_was_sent_from_the_outbox()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Weigh(browser, "80", "2026-12-03");

        var saved = await Force(browser, squat, "100", "2026-12-03");
        var banner = (await Page(browser, saved)).QuerySelector(".alert-pr li")!;
        Assert.Contains("100 kg, soit 1,25 × ton poids", Flat(banner.TextContent), StringComparison.Ordinal);

        var queued = await Force(browser, squat, "110", "2026-12-03", queued: true);
        var page = await Page(browser, queued);
        Assert.Contains("110 kg", page.QuerySelector(".alert-pr li")!.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain(Ratio, page.QuerySelector(".alert-pr")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_setting_on_Poids_is_on_by_default_and_hides_everything_but_the_weight()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Weigh(browser, "80", "2026-12-03");
        await Record(browser, squat, 1, "100", "2026-12-03");

        var weights = await Page(browser, "/profile/weight");
        var form = weights.QuerySelector("form[data-choice-save=WeightWithPrs]")!;
        Assert.Equal("Ton poids avec tes PR", form.QuerySelector("legend")!.TextContent);
        Assert.Equal([("Afficher", true), ("Masquer", false)], form.QuerySelectorAll(".seg-item").Select(i => (i.QuerySelector("label")!.TextContent, i.QuerySelector("input")!.HasAttribute("checked"))));
        Assert.StartsWith("Le ratio de chaque record à ton poids", form.QuerySelector(".hint")!.TextContent, StringComparison.Ordinal);
        Assert.Contains(Ratio, (await Page(browser, $"/lifts/{squat}")).Body!.TextContent, StringComparison.Ordinal);

        var hidden = await browser.Post("/profile/weight?handler=WithPrs", await browser.AntiforgeryToken("/profile/weight"), ("WeightWithPrs", "hide"));
        Assert.Equal("/profile/weight?withPrsSaved=true", hidden.Headers.Location!.OriginalString);
        Assert.True((await Page(browser, "/profile/weight")).QuerySelector("#pw-hide")!.HasAttribute("checked"));

        var lift = await Page(browser, $"/lifts/{squat}");
        Assert.DoesNotContain(Ratio, lift.Body!.TextContent, StringComparison.Ordinal);
        Assert.Null(lift.QuerySelector("section[aria-labelledby=h-weight]"));
        var pr = await Page(browser, (await Record(browser, squat, 1, "105", "2026-12-03")).Headers.Location!.OriginalString);
        Assert.DoesNotContain(Ratio, pr.Body!.TextContent, StringComparison.Ordinal);
        var session = await Page(browser, await Force(browser, squat, "110", "2026-12-03"));
        Assert.DoesNotContain(Ratio, session.Body!.TextContent, StringComparison.Ordinal);
        // The weight itself stays in Profil.
        Assert.Contains("80 kg", (await Page(browser, "/profile/weight")).QuerySelector("main")!.TextContent, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.BadRequest, (await browser.Post("/profile/weight?handler=WithPrs", await browser.AntiforgeryToken("/profile/weight"), ("WeightWithPrs", "maybe"))).StatusCode);
        await browser.Post("/profile/weight?handler=WithPrs", await browser.AntiforgeryToken("/profile/weight"), ("WeightWithPrs", "show"));
        Assert.Contains(Ratio, (await Page(browser, $"/lifts/{squat}")).Body!.TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Chalker-Copy", "1")]
    [InlineData("Sec-Fetch-Mode", "same-origin")]
    [InlineData("Sec-Fetch-Mode", "cors")]
    public async Task The_copies_kept_on_the_phone_carry_no_weight(string header, string value)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Weigh(browser, "80", "2026-12-03");
        await Record(browser, squat, 1, "100", "2026-12-03");

        using var copy = new HttpRequestMessage(HttpMethod.Get, new Uri($"/lifts/{squat}", UriKind.Relative));
        copy.Headers.Add(header, value);
        var copied = (await (await browser.SendAsync(copy, TestContext.Current.CancellationToken)).ReadHtml()).Body!.TextContent;
        Assert.Contains("100 kg", copied, StringComparison.Ordinal);
        Assert.DoesNotContain(Ratio, copied, StringComparison.Ordinal);
        Assert.DoesNotContain("80,0 kg", copied, StringComparison.Ordinal);

        // A page the athlete opens is a navigation.
        using var opened = new HttpRequestMessage(HttpMethod.Get, new Uri($"/lifts/{squat}", UriKind.Relative));
        opened.Headers.Add("Sec-Fetch-Mode", "navigate");
        Assert.Contains(Ratio, (await (await browser.SendAsync(opened, TestContext.Current.CancellationToken)).ReadHtml()).Body!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_a_weigh_in_nothing_changes_and_no_athlete_gets_the_weight_of_another()
    {
        var a = await _app.SignedInBrowser(StubUser.Member("athlete-a", "Athlete A"));
        var b = await _app.SignedInBrowser(StubUser.Member("athlete-b", "Athlete B"));
        var squat = await LiftId("back squat");
        await Weigh(a, "80", "2026-12-03");
        await Record(a, squat, 1, "100", "2026-12-03");
        await Record(b, squat, 1, "90", "2026-12-03");

        var page = await Page(b, $"/lifts/{squat}");

        Assert.DoesNotContain(Ratio, page.Body!.TextContent, StringComparison.Ordinal);
        Assert.Null(page.QuerySelector("section[aria-labelledby=h-weight]"));
        Assert.DoesNotContain("100 kg", page.Body!.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain(Ratio, (await Page(b, "/prs")).Body!.TextContent, StringComparison.Ordinal);
        // The PR board does not change, with a weight either.
        Assert.DoesNotContain(Ratio, (await Page(a, "/prs")).Body!.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain(_app.Logs.Lines, l => l.Contains("1,25", StringComparison.Ordinal) || l.Contains("1.25", StringComparison.Ordinal));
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

    private static async Task<HttpResponseMessage> Record(HttpClient browser, Guid lift, int reps, string load, string date)
    {
        var response = await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", lift.ToString()), ("Reps", reps.ToString(CultureInfo.InvariantCulture)), ("Load", load), ("Date", date), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response;
    }

    /// <summary>A done session with one Force set of a single rep: a PR when it is heavier; the address it lands on.</summary>
    private static async Task<string> Force(HttpClient browser, Guid lift, string load, string date, bool queued = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/sessions/new", UriKind.Relative))
        {
            Content = new FormUrlEncodedContent(
            [
                new("__RequestVerificationToken", await browser.AntiforgeryToken("/sessions/new")), new("Date", date), new("Parts[0].Type", "strength"), new("Parts[0].ForceCapMin", "20"),
                new("Parts[0].Lift", lift.ToString()), new("Parts[0].Sets[0].Reps", "1"), new("Parts[0].Sets[0].Load", load),
            ]),
        };
        if (queued)
        {
            request.Headers.Add("Chalker-Queued", "1");
        }

        var response = await browser.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }
}
