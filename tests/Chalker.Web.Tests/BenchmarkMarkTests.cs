using System.Globalization;
using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #602, ADR 0047: marking a part of a done session as an attempt of a benchmark version afterwards, and unmarking it.
public class BenchmarkMarkTests(PostgresServer postgres) : IAsyncLifetime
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
    public async Task The_button_is_under_each_unmarked_scored_part_of_a_done_session_only()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        var done = await Log(athlete, "2026-12-12", await Fran(271, mark: false), await Fran(300, mark: true), await Cindy(), await Strength(), new PartFields(PartType.FreeForm, "Stretching"));
        var planned = await Log(athlete, "2026-12-10", await Fran(271, mark: false));
        await Plan(planned);

        var page = await (await browser.Get($"/sessions/{done}")).ReadHtml();
        var plan = await (await browser.Get($"/sessions/{planned}")).ReadHtml();

        var sections = page.QuerySelectorAll("section.card[aria-label]").ToList();
        Assert.Equal(5, sections.Count);
        Assert.Equal([$"/sessions/{done}/parts/0/benchmark", null, $"/sessions/{done}/parts/2/benchmark", null, null],
            sections.Select(s => s.QuerySelector("a.btn.btn-sm")?.GetAttribute("href")));
        var button = sections[0].QuerySelector("a.btn.btn-sm")!;
        Assert.Equal("C’est un benchmark", button.TextContent.Trim());
        Assert.NotNull(button.QuerySelector("use[href$='#i-trophy']"));
        // A marked part offers to undo it instead, as a form button.
        var undo = sections[1].QuerySelector("form button.btn-sm.btn-ghost")!;
        Assert.Equal("Ce n’est pas un benchmark", undo.TextContent.Trim());
        Assert.Equal($"/sessions/{done}/parts/1/benchmark?handler=Unmark", undo.ParentElement!.GetAttribute("action"));
        Assert.Equal(1, page.QuerySelectorAll("form button.btn-ghost[type=submit]").Count(b => b.TextContent.Contains("Ce n’est pas")));
        Assert.Empty(plan.QuerySelectorAll("section.card a.btn-sm, section.card form button.btn-sm"));
    }

    [Fact]
    public async Task The_choice_page_lists_only_the_benchmarks_of_the_parts_type_with_Rx_checked()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        var id = await Log(athlete, "2026-12-12", await Fran(271, mark: false), await Cindy(mark: false));
        var catalogue = _app.Services.GetRequiredService<BenchmarkCatalogue>();

        var forTime = await (await browser.Get($"/sessions/{id}/parts/0/benchmark")).ReadHtml();
        var amrap = await (await browser.Get($"/sessions/{id}/parts/1/benchmark")).ReadHtml();

        Assert.Equal("Quel benchmark ?", forTime.QuerySelector("h1")!.TextContent);
        Assert.Equal("Pour la partie For Time du sam. 12 déc.", forTime.QuerySelector("main p.muted")!.TextContent);
        Assert.Equal(["Rx", "Scaled", "Beginner"], forTime.QuerySelectorAll(".seg label").Select(l => l.TextContent));
        Assert.Equal(["rx"], forTime.QuerySelectorAll(".seg input[checked]").Select(i => i.GetAttribute("value")));
        Assert.Contains("marquée « modifié »", forTime.QuerySelector("#ver-hint")!.TextContent);
        Assert.Equal(catalogue.All.Where(b => b.Type == PartType.ForTime).Select(b => b.Key), forTime.QuerySelectorAll("input[name=benchmark]").Select(i => i.GetAttribute("value")));
        Assert.Equal(catalogue.All.Where(b => b.Type == PartType.Amrap).Select(b => b.Key), amrap.QuerySelectorAll("input[name=benchmark]").Select(i => i.GetAttribute("value")));
        Assert.Contains("21-15-9 Thruster, Pull-up · cap 12 min", forTime.QuerySelector("label[for=b-fran]")!.TextContent);
        Assert.Equal("Marquer", forTime.QuerySelector(".actionbar button")!.TextContent.Trim());
        Assert.Equal($"/sessions/{id}", forTime.QuerySelector(".back-title a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task Marking_titles_the_part_like_one_started_from_the_catalogue_and_compares_it_with_the_previous_attempt()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        await Log(athlete, "2026-12-03", await Fran(295));
        var id = await Log(athlete, "2026-12-12", await Fran(271, mark: false));

        var marked = await Mark(browser, id, 0, "fran", "rx");

        Assert.Equal(HttpStatusCode.Redirect, marked.StatusCode);
        Assert.Equal($"/sessions/{id}", marked.Headers.Location!.OriginalString);
        var page = await (await browser.Get($"/sessions/{id}")).ReadHtml();
        Assert.Equal("Partie marquée Fran · Rx", page.QuerySelector(".alert-success .alert-title")!.TextContent);
        Assert.Equal("Fran · Rx", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal("Fran · Rx", page.QuerySelector("section.card .part-kind")!.TextContent);
        Assert.Null(page.QuerySelector(".tag-modified"));
        var comparison = page.QuerySelector("[data-comparison]")!;
        Assert.Equal("Mieux que la dernière fois, et ton meilleur Fran · Rx.", comparison.QuerySelector("strong")!.TextContent);
        Assert.Equal(["4:31", "4:55"], comparison.QuerySelectorAll(".stack-sm").Select(r => r.QuerySelector(".num")!.TextContent).Take(2));
        // Told once.
        Assert.Null((await (await browser.Get($"/sessions/{id}")).ReadHtml()).QuerySelector(".alert-success"));
        // The part now shows in the history of the benchmark.
        var history = await (await browser.Get($"/sessions/benchmarks/fran/history?from={id}")).ReadHtml();
        Assert.Equal(2, history.QuerySelectorAll("li.session-fold").Length);
    }

    [Fact]
    public async Task A_part_that_differs_from_the_version_is_modified_and_still_compared_and_Scaled_is_chosen_by_the_athlete()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        var id = await Log(athlete, "2026-12-12", await Fran(271, kg: "35", mark: false));

        await Mark(browser, id, 0, "fran", "rx");
        var rx = await (await browser.Get($"/sessions/{id}")).ReadHtml();
        await Mark(browser, id, 0, "fran", "scaled", await VersionOf(browser, id));
        var scaled = await (await browser.Get($"/sessions/{id}")).ReadHtml();

        Assert.Equal("modifié", rx.QuerySelector(".back-title .tag-modified")!.TextContent);
        Assert.Equal(["35 kg"], rx.QuerySelectorAll(".movement-lines .changed").Select(c => c.TextContent).Take(1));
        Assert.NotNull(rx.QuerySelector("[data-comparison]"));
        Assert.Equal("Fran · Scaled", scaled.QuerySelector("main h1")!.TextContent);
    }

    [Fact]
    public async Task While_no_Homme_or_Femme_is_chosen_nothing_is_asked_and_loads_are_not_compared()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("athlete-c", "athlete-c"));
        var athlete = Guid.Parse(Assert.Single((await browser.Get("/profile")).Headers.GetValues("Chalker-Athlete")));
        var id = await Log(athlete, "2026-12-12", await Fran(271, kg: "35", mark: false));

        var choice = await browser.Get($"/sessions/{id}/parts/0/benchmark");
        await Mark(browser, id, 0, "fran", "rx");
        var page = await (await browser.Get($"/sessions/{id}")).ReadHtml();

        Assert.Equal(HttpStatusCode.OK, choice.StatusCode);
        Assert.DoesNotContain("BenchmarkLoads", await choice.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("Fran · Rx", page.QuerySelector("main h1")!.TextContent);
        Assert.Null(page.QuerySelector(".tag-modified"));
    }

    [Fact]
    public async Task Unmarking_makes_the_part_ordinary_again_and_removes_it_from_the_comparisons_and_the_history()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        var earlier = await Log(athlete, "2026-12-03", await Fran(295));
        var id = await Log(athlete, "2026-12-12", await Fran(271));

        var form = (await (await browser.Get($"/sessions/{id}")).ReadHtml()).QuerySelector("form[action*='handler=Unmark']")!;
        var response = await browser.Post(form.GetAttribute("action")!, form.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value"), ("Version", form.QuerySelector("input[name=Version]")!.GetAttribute("value")!));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var page = await (await browser.Get($"/sessions/{id}")).ReadHtml();
        Assert.Equal("For Time · cap 12′", page.QuerySelector("main h1")!.TextContent);
        Assert.Null(page.QuerySelector("[data-comparison]"));
        Assert.NotNull(page.QuerySelector("a.btn-sm[href$='/parts/0/benchmark']"));
        var history = await (await browser.Get($"/sessions/benchmarks/fran/history?from={earlier}")).ReadHtml();
        Assert.Single(history.QuerySelectorAll("li.session-fold"));
        Assert.Empty((await (await browser.Get($"/sessions/{earlier}")).ReadHtml()).QuerySelectorAll("[data-comparison] .stack-sm").Skip(1));
    }

    [Fact]
    public async Task A_stale_version_is_refused_and_changes_nothing_for_a_mark_and_an_unmark()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        var id = await Log(athlete, "2026-12-12", await Fran(271, mark: false), await Fran(280));
        var held = await VersionOf(browser, id);
        await Mark(browser, id, 0, "fran", "rx", held);

        var mark = await Mark(browser, id, 0, "fran", "scaled", held);
        var unmark = await browser.Post($"/sessions/{id}/parts/1/benchmark?handler=Unmark", await browser.AntiforgeryToken($"/sessions/{id}/parts/0/benchmark"), ("Version", held));

        Assert.Equal(HttpStatusCode.OK, mark.StatusCode);
        Assert.Contains("Modifié entre-temps", (await mark.ReadHtml()).QuerySelector(".alert-warn")!.TextContent);
        Assert.Equal(HttpStatusCode.OK, unmark.StatusCode);
        Assert.Contains("Modifié entre-temps", (await unmark.ReadHtml()).QuerySelector(".alert-warn")!.TextContent);
        await using var db = AsAthlete(athlete);
        Assert.Equal(["fran rx", "fran rx"], await Stored(db, id));
    }

    [Fact]
    public async Task A_replayed_post_from_an_older_state_gets_the_conflict_to_read()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        var id = await Log(athlete, "2026-12-12", await Fran(271, mark: false));
        var held = await VersionOf(browser, id);
        await Mark(browser, id, 0, "fran", "rx", held);

        var request = new HttpRequestMessage(HttpMethod.Post, $"/sessions/{id}/parts/0/benchmark")
        {
            Content = new FormUrlEncodedContent([new("benchmark", "fran"), new("level", "scaled"), new("Version", held), new("__RequestVerificationToken", await browser.AntiforgeryToken($"/sessions/{id}/parts/0/benchmark"))]),
        };
        request.Headers.Add(AppliedOnce.Header, "1");
        var response = await browser.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("cindy", "rx", HttpStatusCode.BadRequest)]
    [InlineData("nothing", "rx", HttpStatusCode.BadRequest)]
    [InlineData("fran", "intermediate", HttpStatusCode.BadRequest)]
    [InlineData(null, "rx", HttpStatusCode.OK)]
    public async Task A_wrong_type_an_unknown_key_or_version_is_refused_and_no_choice_asks_again(string? key, string level, HttpStatusCode expected)
    {
        var (browser, athlete) = await Athlete("athlete-a");
        var id = await Log(athlete, "2026-12-12", await Fran(271, mark: false));

        var response = await Mark(browser, id, 0, key, level);

        Assert.Equal(expected, response.StatusCode);
        await using var db = AsAthlete(athlete);
        Assert.Equal(["none"], await Stored(db, id));
        if (key is null)
        {
            Assert.Equal("Choisis un benchmark.", (await response.ReadHtml()).QuerySelector(".error-msg")!.TextContent);
        }
    }

    [Fact]
    public async Task A_plan_a_missing_position_a_part_without_score_and_another_athletes_session_are_not_found()
    {
        var (browser, athlete) = await Athlete("athlete-a");
        var (other, _) = await Athlete("athlete-b");
        var done = await Log(athlete, "2026-12-12", await Fran(271, mark: false), await Strength());
        var planned = await Log(athlete, "2026-12-10", await Fran(271, mark: false));
        await Plan(planned);

        foreach (var (actor, path) in new[] { (browser, $"/sessions/{planned}/parts/0/benchmark"), (browser, $"/sessions/{done}/parts/5/benchmark"), (browser, $"/sessions/{done}/parts/1/benchmark"), (other, $"/sessions/{done}/parts/0/benchmark") })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await actor.Get(path)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await actor.Post(path, await actor.AntiforgeryToken("/profile"), ("benchmark", "fran"), ("level", "rx"))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await actor.Post(path + "?handler=Unmark", await actor.AntiforgeryToken("/profile"))).StatusCode);
        }

        await using var db = AsAthlete(athlete);
        Assert.Equal(["none", "none"], await Stored(db, done));
    }

    [Fact]
    public async Task Another_athlete_cannot_see_or_change_the_mark_of_my_part() =>
        await _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            var saved = await athleteA.Post("/sessions/new", await athleteA.AntiforgeryToken("/sessions/new"),
                ("Date", "2026-12-03"), ("Parts[0].Type", "for_time"), ("Parts[0].CapMin", "12"), ("Parts[0].Description", "Fran"), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "6"), ("Parts[0].TimeSec", "12"));
            var path = $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/parts/0/benchmark";
            return new IsolationCase(
                [(HttpMethod.Get, path), (HttpMethod.Post, path), (HttpMethod.Post, path + "?handler=Unmark")],
                async owner => Assert.Equal(HttpStatusCode.OK, (await owner.Get(path)).StatusCode));
        });

    private async Task<(HttpClient Browser, Guid Athlete)> Athlete(string subject)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member(subject, subject));
        await browser.Post("/profile?handler=BenchmarkLoads", await browser.AntiforgeryToken("/profile"), ("BenchmarkLoads", "men"));
        return (browser, Guid.Parse(Assert.Single((await browser.Get("/profile")).Headers.GetValues("Chalker-Athlete"))));
    }

    /// <summary>The post of the choice page, with the version the session's page holds unless <paramref name="held"/> is given.</summary>
    private static async Task<HttpResponseMessage> Mark(HttpClient browser, Guid id, int position, string? key, string level, string? held = null)
    {
        var path = $"/sessions/{id}/parts/{position}/benchmark";
        var page = await (await browser.Get(path)).ReadHtml();
        var fields = new List<(string, string)> { ("level", level), ("Version", held ?? page.QuerySelector("input[name=Version]")?.GetAttribute("value") ?? "") };
        if (key is not null)
        {
            fields.Add(("benchmark", key));
        }

        return await browser.Post(path, page.QuerySelector("input[name=__RequestVerificationToken]")?.GetAttribute("value") ?? await browser.AntiforgeryToken("/profile"), [.. fields]);
    }

    private static async Task<string> VersionOf(HttpClient browser, Guid id) =>
        (await (await browser.Get($"/sessions/{id}/parts/0/benchmark")).ReadHtml()).QuerySelector("input[name=Version]")!.GetAttribute("value")!;

    private async Task<Guid> IdOf(string movement)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements.AsNoTracking().Where(m => m.Name == movement).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<PartFields> Fran(int seconds, string? kg = null, bool mark = true)
    {
        kg ??= "43";
        var thruster = await IdOf("Thruster");
        var pullUp = await IdOf("Pull-up");
        return new(PartType.ForTime, "21-15-9", CapMinutes: "12", Outcome: ForTimeOutcome.Finished, TimeMinutes: (seconds / 60).ToString(CultureInfo.InvariantCulture), TimeSeconds: (seconds % 60).ToString(CultureInfo.InvariantCulture),
            Movements: [new(thruster, "21", [new("kg", kg)], MoreSets: [new("15", [new("kg", kg)]), new("9", [new("kg", kg)])]), new(pullUp, "21", MoreSets: [new("15"), new("9")])],
            BenchmarkKey: mark ? "fran" : null, BenchmarkVersion: mark ? "rx" : null);
    }

    private async Task<PartFields> Cindy(bool mark = false) =>
        new(PartType.Amrap, "Cindy", DurationMinutes: "20", Rounds: "18", ExtraReps: "7",
            Movements: [new(await IdOf("Pull-up"), "5"), new(await IdOf("Push-up"), "10"), new(await IdOf("Air squat"), "15")], BenchmarkKey: mark ? "cindy" : null, BenchmarkVersion: mark ? "rx" : null);

    private async Task<PartFields> Strength() =>
        new(PartType.Strength, null, CapMinutes: "20", Lifts: [await IdOf("Back squat")], Sets: [new("1", "100")]);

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

    private async Task Plan(Guid id)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.ExecuteSqlAsync($"update sessions set is_planned = true where id = {id}", TestContext.Current.CancellationToken);
    }

    private ChalkerDbContext AsAthlete(Guid athlete)
    {
        var scope = _app.Services.CreateAsyncScope();
        _scopes.Add(scope);
        return new ChalkerDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
    }

    /// <summary>"fran rx" or "none" for each part of the session, in order.</summary>
    private static async Task<List<string>> Stored(ChalkerDbContext db, Guid session) =>
        [.. (await db.SessionParts.Where(p => p.SessionId == session).OrderBy(p => p.Position).Select(p => new { p.BenchmarkKey, p.BenchmarkVersion }).ToListAsync(TestContext.Current.CancellationToken))
            .Select(p => p.BenchmarkKey is null ? "none" : $"{p.BenchmarkKey} {BenchmarkCatalogue.Code(p.BenchmarkVersion!.Value)}")];
}
