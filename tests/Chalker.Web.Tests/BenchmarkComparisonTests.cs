using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #9, ADR 0047: the comparison card on an attempt's page, and « Précédents résultats ».
public class BenchmarkComparisonTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly DateTime Now = new(2026, 12, 17, 23, 0, 0);
    private readonly ChalkerFactory _app = new(postgres);
    private readonly List<AsyncServiceScope> _scopes = [];

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public async ValueTask DisposeAsync()
    {
        foreach (var scope in _scopes)
        {
            await scope.DisposeAsync();
        }

        await _app.DisposeAsync();
    }

    [Fact]
    public async Task A_new_best_says_so_with_the_previous_modified_attempt_its_tag_and_the_differences_in_seconds_and_per_cent()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        await Log(athlete, "2026-10-20", await Fran(288));
        await Log(athlete, "2026-12-03", await Fran(295, kg: "35"));
        var last = await Log(athlete, "2026-12-10", await Fran(271));

        var card = (await (await browser.Get($"/sessions/{last}")).ReadHtml()).QuerySelector("[data-comparison]")!;

        Assert.Equal("Comparaison", card.QuerySelector("h2")!.TextContent);
        Assert.Equal("Mieux que la dernière fois, et ton meilleur Fran · Rx.", card.QuerySelector("strong")!.TextContent);
        Assert.Equal("Nouveau meilleur", card.QuerySelector(".tag-pr")!.TextContent);
        var rows = card.QuerySelectorAll(".stack-sm").ToList();
        Assert.Equal(["Ce résultat", "Précédent", "Meilleur avant"], rows.Select(r => r.QuerySelector(".eyebrow")!.TextContent));
        Assert.Equal(["4:31", "4:55", "4:48"], rows.Select(r => r.QuerySelector(".num")!.TextContent));
        Assert.Equal(["10 déc.", "3 déc.", "20 oct."], rows.Select(r => r.QuerySelector(".muted")!.TextContent));
        Assert.Null(rows[0].QuerySelector(".tag-modified"));
        Assert.Equal("modifié", rows[1].QuerySelector(".tag-modified")!.TextContent);
        Assert.Equal(["35 kg"], rows[1].QuerySelectorAll(".changed").Select(c => c.TextContent));
        Assert.Equal("−24 s · −8,1 % (mieux)", rows[1].QuerySelector(".delta-up")!.TextContent);
        Assert.Null(rows[1].QuerySelector(".tag:not(.tag-modified)"));
        Assert.Equal("−17 s · −5,9 % (mieux)", rows[2].QuerySelector(".delta-up")!.TextContent);
        Assert.Equal("Variation normale", rows[2].QuerySelector(".tag")!.TextContent);
        Assert.Contains("Moins de 6", card.QuerySelector("p.muted.small")!.TextContent);
        Assert.Equal($"/sessions/benchmarks/fran/history?from={last}", card.QuerySelector("a.btn")!.GetAttribute("href"));
        // The card comes after the score band and before the parts.
        var main = card.ParentElement!;
        Assert.True(main.Children.ToList().IndexOf(card) > main.Children.ToList().IndexOf(main.QuerySelector(".score-band")!));
        Assert.True(main.Children.ToList().IndexOf(card) < main.Children.ToList().IndexOf(main.QuerySelector("section[aria-label]")!));
    }

    [Fact]
    public async Task A_worse_result_within_normal_variation_says_so_and_a_later_attempt_does_not_change_an_earlier_page()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        await Log(athlete, "2026-11-19", await Fran(262));
        var worse = await Log(athlete, "2026-12-03", await Fran(270));

        var before = (await (await browser.Get($"/sessions/{worse}")).ReadHtml()).QuerySelector("[data-comparison]")!;
        await Log(athlete, "2026-12-10", await Fran(200));
        var after = (await (await browser.Get($"/sessions/{worse}")).ReadHtml()).QuerySelector("[data-comparison]")!;

        Assert.Equal("Moins bien que la dernière fois, dans la variation normale.", before.QuerySelector("strong")!.TextContent);
        Assert.Equal(["Ce résultat", "Précédent", "Meilleur"], before.QuerySelectorAll(".eyebrow").Select(e => e.TextContent));
        Assert.Equal("+8 s · +3,1 % (moins bien)", before.QuerySelector(".delta-down")!.TextContent);
        Assert.Null(before.QuerySelector(".tag-pr"));
        Assert.Equal(before.InnerHtml, after.InnerHtml);
    }

    [Fact]
    public async Task A_first_attempt_has_nothing_to_compare_and_the_other_versions_do_not_count()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        await Log(athlete, "2026-11-01", await Fran(250, "scaled"));
        var first = await Log(athlete, "2026-12-10", await Fran(271));

        var card = (await (await browser.Get($"/sessions/{first}")).ReadHtml()).QuerySelector("[data-comparison]")!;

        Assert.Equal("Ton premier Fran · Rx. Rien à comparer pour l’instant.", card.QuerySelector("strong")!.TextContent);
        Assert.Equal(["Ce résultat"], card.QuerySelectorAll(".eyebrow").Select(e => e.TextContent));
        Assert.Contains("Ton résultat en Scaled ne compte pas", card.QuerySelector("p.muted.small")!.TextContent);
        Assert.Null(card.QuerySelector(".delta-up, .delta-down"));
    }

    [Fact]
    public async Task Two_capped_results_compare_their_reps_missing_but_not_with_reps_done()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        await Log(athlete, "2026-11-01", (await Capped(1)) with { RepsMissing = null, RepsAtCap = "60" });
        var unlike = await Log(athlete, "2026-11-12", await Capped(20));
        var better = await Log(athlete, "2026-12-10", await Capped(15));

        var first = (await (await browser.Get($"/sessions/{unlike}")).ReadHtml()).QuerySelector("[data-comparison]")!;
        var second = (await (await browser.Get($"/sessions/{better}")).ReadHtml()).QuerySelector("[data-comparison]")!;

        Assert.Equal("Pas comparable à la dernière fois.", first.QuerySelector("strong")!.TextContent);
        Assert.Equal(["Cap 12:00 · 20 reps manquantes", "Cap 12:00 · 60 reps faites"], first.QuerySelectorAll(".num").Take(2).Select(n => n.TextContent));
        Assert.Contains("L’un compte les reps faites au cap, l’autre les reps manquantes\u00a0: pas d’écart.", first.TextContent);
        Assert.Null(first.QuerySelector(".delta-up, .delta-down, .tag-pr"));
        Assert.StartsWith("Mieux que la dernière fois", second.QuerySelector("strong")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("−5 reps manquantes · −25,0 % (mieux)", second.QuerySelector(".delta-up")!.TextContent);
    }

    [Fact]
    public async Task A_finished_time_against_a_capped_result_has_no_figure_and_an_amrap_shows_its_total_reps()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        await Log(athlete, "2026-11-12", await Capped(72));
        var finished = await Log(athlete, "2026-12-10", await Fran(700));
        await Log(athlete, "2026-11-26", await Cindy(17, 22));
        var cindy = await Log(athlete, "2026-12-11", await Cindy(18, 7));

        var capped = (await (await browser.Get($"/sessions/{finished}")).ReadHtml()).QuerySelector("[data-comparison]")!;
        var amrap = (await (await browser.Get($"/sessions/{cindy}")).ReadHtml()).QuerySelector("[data-comparison]")!;

        Assert.Equal("Mieux que la dernière fois\u00a0: terminé sous le cap.", capped.QuerySelector("strong")!.TextContent);
        Assert.Equal("Cap 12:00 · 72 reps manquantes", capped.QuerySelectorAll(".num")[1].TextContent);
        Assert.Null(capped.QuerySelector(".delta-up, .delta-down"));
        Assert.Contains("Le précédent a atteint le cap\u00a0: pas d’écart chiffré.", capped.TextContent);
        Assert.Equal(["18t + 7", "17t + 22"], amrap.QuerySelectorAll(".num").Take(2).Select(n => n.TextContent));
        Assert.Contains("547 reps", amrap.TextContent);
        Assert.Equal("+15 reps · +2,8 % (mieux)", amrap.QuerySelector(".delta-up")!.TextContent);
        Assert.Contains("Un tour de Cindy compte 30 reps", amrap.TextContent);
    }

    [Fact]
    public async Task A_modified_attempt_carries_its_tag_on_its_own_row_and_a_session_that_is_not_an_attempt_has_no_card()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        await Log(athlete, "2026-10-20", await Fran(288));
        var modified = await Log(athlete, "2026-12-03", await Fran(295, kg: "35"));
        var plain = await Log(athlete, "2026-12-04", await Fran(300, mark: false));

        var card = (await (await browser.Get($"/sessions/{modified}")).ReadHtml()).QuerySelector("[data-comparison]")!;

        Assert.Equal("modifié", card.QuerySelector(".stack-sm .tag-modified")!.TextContent);
        Assert.Equal("Ce résultat", card.QuerySelector(".tag-modified")!.ParentElement!.ParentElement!.QuerySelector(".eyebrow")!.TextContent);
        Assert.Equal("Moins bien que la dernière fois, dans la variation normale.", card.QuerySelector("strong")!.TextContent);
        Assert.Contains("prescription modifiée", card.TextContent);
        Assert.Null((await (await browser.Get($"/sessions/{plain}")).ReadHtml()).QuerySelector("[data-comparison]"));
    }

    [Fact]
    public async Task Previous_results_lists_every_version_newest_first_with_only_that_benchmarks_part_and_tags_the_best_of_each_version()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        var (_, stranger) = await Athlete("athlete-b");
        await Log(stranger, "2026-12-09", await Fran(100));
        await Log(athlete, "2026-10-20", await Fran(288));
        var modified = await Log(athlete, "2026-12-03", await Fran(295, kg: "35"));
        await Log(athlete, "2026-11-05", await Fran(400, "scaled"));
        await Log(athlete, "2026-12-01", await Fran(350, "scaled"));
        // A session with a Fran and a Cindy: only the Fran is drawn.
        var both = await Log(athlete, "2026-12-10", await Fran(271), await Cindy(18, 7));
        await Log(athlete, "2026-12-11", await Cindy(18, 7));

        var page = await (await browser.Get($"/sessions/benchmarks/fran/history?from={both}")).ReadHtml();

        Assert.Equal("Fran", page.QuerySelector("h1")!.TextContent);
        Assert.Equal("Précédents résultats, toutes versions.", page.QuerySelector("main p.muted")!.TextContent);
        Assert.Equal($"/sessions/{both}", page.QuerySelector(".back-title a")!.GetAttribute("href"));
        var cards = page.QuerySelectorAll("li.session-fold").ToList();
        Assert.Equal(5, cards.Count);
        Assert.Equal(["Fran · Rx", "Fran · Rx", "Fran · Scaled", "Fran · Scaled", "Fran · Rx"], cards.Select(c => c.QuerySelector(".item-title a")!.FirstChild!.TextContent));
        Assert.Equal(["4:31", "4:55", "5:50", "6:40", "4:48"], cards.Select(c => c.QuerySelector(".score-hero .num")!.TextContent));
        Assert.All(cards, c => Assert.Single(c.QuerySelectorAll("section.part-tiles")));
        Assert.Equal(new string?[] { "Meilleur", null, "Meilleur", null, null }, cards.Select(c => c.QuerySelector(".session-head > .tag-pr")?.TextContent));
        Assert.Equal(["modifié"], page.QuerySelectorAll(".session-head > .tag-modified").Select(t => t.TextContent));
        Assert.Equal(["35 kg"], page.QuerySelectorAll(".tile-scheme .changed").Select(c => c.TextContent));
        Assert.Equal(5, page.QuerySelectorAll("li.day-sep").Length);
        Assert.Contains($"/sessions/{modified}", cards.Select(c => c.QuerySelector(".item-title a")!.GetAttribute("href")));
        Assert.Null(page.QuerySelector(".cal, a[href^='/sessions/choose']"));
        Assert.DoesNotContain("1:40", page.QuerySelector("main")!.TextContent);
    }

    [Fact]
    public async Task Previous_results_of_a_benchmark_the_athlete_never_did_is_empty_and_an_unknown_one_is_not_found()
    {
        var (browser, _) = await Athlete("athlete-a");

        var page = await (await browser.Get("/sessions/benchmarks/grace/history")).ReadHtml();
        var missing = await browser.Get("/sessions/benchmarks/nothing/history");

        Assert.Equal("Aucun résultat pour l’instant.", page.QuerySelector("main p:not(.muted)")!.TextContent);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, missing.StatusCode);
    }

    private async Task<(HttpClient Browser, Guid Athlete)> Athlete(string subject)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member(subject, subject));
        await browser.Post("/profile?handler=Sex", await browser.AntiforgeryToken("/profile"), ("Sex", "men"));
        return (browser, Guid.Parse(Assert.Single((await browser.Get("/profile")).Headers.GetValues("Chalker-Athlete"))));
    }

    private async Task<Guid> IdOf(string movement)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements.AsNoTracking().Where(m => m.Name == movement).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A Fran of that time (marked as an attempt of the version unless <paramref name="mark"/> is false), its Thruster at <paramref name="kg"/>.</summary>
    private async Task<PartFields> Fran(int seconds, string version = "rx", string? kg = null, bool mark = true)
    {
        // The prescription of the version: Scaled is a lighter Thruster and fewer pull-ups.
        kg ??= version == "scaled" ? "34" : "43";
        var pullUps = version == "scaled" ? new[] { "12", "9", "6" } : ["21", "15", "9"];
        var thruster = await IdOf("Thruster");
        var pullUp = await IdOf("Pull-up");
        return new(PartType.ForTime, "21-15-9", CapMinutes: "12", Outcome: ForTimeOutcome.Finished, TimeMinutes: (seconds / 60).ToString(CultureInfo.InvariantCulture), TimeSeconds: (seconds % 60).ToString(CultureInfo.InvariantCulture),
            Movements: [new(thruster, "21", [new("kg", kg)], MoreSets: [new("15", [new("kg", kg)]), new("9", [new("kg", kg)])]), new(pullUp, pullUps[0], MoreSets: [new(pullUps[1]), new(pullUps[2])])],
            BenchmarkKey: mark ? "fran" : null, BenchmarkVersion: mark ? version : null);
    }

    private async Task<PartFields> Capped(int reps) =>
        (await Fran(0)) with { Outcome = ForTimeOutcome.Capped, RepsMissing = reps.ToString(CultureInfo.InvariantCulture), TimeMinutes = null, TimeSeconds = null };

    private async Task<PartFields> Cindy(int rounds, int extra) =>
        new(PartType.Amrap, "Cindy", DurationMinutes: "20", Rounds: rounds.ToString(CultureInfo.InvariantCulture), ExtraReps: extra.ToString(CultureInfo.InvariantCulture),
            Movements: [new(await IdOf("Pull-up"), "5"), new(await IdOf("Push-up"), "10"), new(await IdOf("Air squat"), "15")], BenchmarkKey: "cindy", BenchmarkVersion: "rx");

    /// <summary>Saves a done session of the athlete on a day; the id of the session.</summary>
    private async Task<Guid> Log(Guid athlete, string day, params PartFields[] parts)
    {
        var scope = _app.Services.CreateAsyncScope();
        _scopes.Add(scope);
        var db = new ChalkerDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
        var performed = DateTime.Parse(day + " 18:30", CultureInfo.InvariantCulture);
        var (value, errors) = SessionInput.Validate(performed, null, parts, Now, benchmarks: scope.ServiceProvider.GetRequiredService<BenchmarkCatalogue>());
        Assert.True(errors.Count == 0, string.Join(",", errors));
        var session = Session.Create(value!, new DateTimeOffset(Now, TimeSpan.Zero));
        db.Sessions.Add(session);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return session.Id;
    }
}
