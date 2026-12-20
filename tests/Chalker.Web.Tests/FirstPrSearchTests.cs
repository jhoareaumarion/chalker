using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #571, ADR 0045: the first-PR search of a strength lift, planned by the PR session page and guided by the run.
public sealed class FirstPrSearchTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    [Fact]
    public async Task The_PR_session_page_flags_a_strength_lift_with_nothing_to_estimate_from_as_a_search_and_not_a_dropped_one()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var bench = await LiftId("bench press");
        var hang = await LiftId("hang power snatch");
        var squat = await LiftId("back squat");

        // A search is told by the flag the page writes; a lift that is dropped has none.
        var page = await (await browser.Get($"/sessions/plan/pr?lift={bench}:3&lift={hang}:1&form=full")).ReadHtml();
        Assert.Equal(["Parts[0].FirstPrSearch"], page.QuerySelectorAll("input[name$='.FirstPrSearch']").Select(i => i.GetAttribute("name")));

        // The back squat has nothing to estimate it from either, until it has a record.
        Assert.Equal(["Parts[0].FirstPrSearch"], (await (await browser.Get($"/sessions/plan/pr?lift={squat}:1&form=full")).ReadHtml()).QuerySelectorAll("input[name$='.FirstPrSearch']").Select(i => i.GetAttribute("name")));
    }

    [Fact]
    public async Task The_run_page_writes_the_kg_to_add_for_each_answer_on_the_sets_of_3_of_a_search_only()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (press, _, _) = await Plan(browser, "bench press", search: true);
        var (squat, _, _) = await Plan(browser, "back squat", search: true);
        var (plain, _, _) = await Plan(browser, "bench press", search: false);

        var bench = (await (await browser.Get(press)).ReadHtml());
        var legs = (await (await browser.Get(squat)).ReadHtml());
        var ordinary = (await (await browser.Get(plain)).ReadHtml());

        // The warm-up has none; the sets of 3 do: upper body, then lower body (10, 5, 2,5 and 5, 2,5, 2,5).
        Assert.Equal(["", "0,0,2.5,2.5,2.5,5"], bench.QuerySelectorAll("[data-step]:not([data-kind=rest])").Select(s => s.GetAttribute("data-search")));
        Assert.Equal(["", "0,0,2.5,5,5,10"], legs.QuerySelectorAll("[data-step]:not([data-kind=rest])").Select(s => s.GetAttribute("data-search")));
        Assert.All(ordinary.QuerySelectorAll("[data-step]"), s => Assert.True(string.IsNullOrEmpty(s.GetAttribute("data-search"))));
        Assert.Equal("180,180,180,180,120,120", bench.QuerySelector("#run")!.GetAttribute("data-search-rests"));
        Assert.Equal("500", bench.QuerySelector("#run")!.GetAttribute("data-max-load"));
        Assert.Null(bench.QuerySelector("[data-step][data-attempt=true]"));
    }

    [Fact]
    public async Task The_sets_the_run_added_are_saved_with_their_reps_in_reserve_and_the_heaviest_set_of_3_is_the_record()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Plan(browser, "bench press", search: true);

        // 25 with 5 or more left, +5: 30 with 3 left, +2,5: 32,5 with 1 left: found.
        var response = await browser.Post(run, token, ("version", version),
            ("results[0].Step", "0"), ("results[0].Reps", "10"), ("results[0].Load", "20"),
            ("results[1].Step", "1"), ("results[1].Reps", "3"), ("results[1].Load", "25"), ("results[1].Reserve", "5"),
            ("results[2].Step", "1"), ("results[2].Extra", "true"), ("results[2].Reps", "3"), ("results[2].Load", "30"), ("results[2].Reserve", "3"),
            ("results[3].Step", "1"), ("results[3].Extra", "true"), ("results[3].Reps", "3"), ("results[3].Load", "32.5"), ("results[3].Reserve", "1"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(["0 10 20.00 ", "1 3 25.00 5", "2 3 30.00 3", "3 3 32.50 1"], await Sets());
        Assert.Equal(["3 32.50"], await Records());
        Assert.Equal(["true"], await Flags());
        var card = await (await browser.Get(response.Headers.Location!.OriginalString)).ReadHtml();
        Assert.Contains("32,5 kg", card.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_failed_set_ends_the_search_and_the_record_is_the_heaviest_set_that_was_lifted()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Plan(browser, "bench press", search: true);

        await browser.Post(run, token, ("version", version),
            ("results[0].Step", "0"), ("results[0].Reps", "10"), ("results[0].Load", "20"),
            ("results[1].Step", "1"), ("results[1].Reps", "3"), ("results[1].Load", "25"), ("results[1].Reserve", "4"),
            ("results[2].Step", "1"), ("results[2].Extra", "true"), ("results[2].Reps", "3"), ("results[2].Load", "27.5"), ("results[2].Failed", "true"));

        Assert.Equal(["3 25.00"], await Records());
    }

    [Fact]
    public async Task A_run_posting_a_reserve_outside_0_to_5_saves_none()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Plan(browser, "bench press", search: true);

        await browser.Post(run, token, ("version", version),
            ("results[0].Step", "0"), ("results[0].Reps", "10"), ("results[0].Load", "20"),
            ("results[1].Step", "1"), ("results[1].Reps", "3"), ("results[1].Load", "25"), ("results[1].Reserve", "9"));

        Assert.Equal(["0 10 20.00 ", "1 3 25.00 "], await Sets());
    }

    [Fact]
    public async Task Correcting_the_session_in_the_form_keeps_the_search_and_the_answers()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Plan(browser, "bench press", search: true);
        var saved = await browser.Post(run, token, ("version", version),
            ("results[0].Step", "0"), ("results[0].Reps", "10"), ("results[0].Load", "20"),
            ("results[1].Step", "1"), ("results[1].Reps", "3"), ("results[1].Load", "25"), ("results[1].Reserve", "1"));
        var edit = Html.EditPath(saved.Headers.Location!.OriginalString);

        var form = await (await browser.Get(edit)).ReadHtml();

        Assert.Equal(["Parts[0].FirstPrSearch"], form.QuerySelectorAll("input[name$='.FirstPrSearch']").Select(i => i.GetAttribute("name")));
        Assert.Equal(["Parts[0].Sets[1].Reserve"], form.QuerySelectorAll("input[name$='.Reserve']").Select(i => i.GetAttribute("name")));
        var again = await browser.Post(edit, await browser.AntiforgeryToken(edit),
            ("Date", LocalNow.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "15"), ("Parts[0].Lift", (await LiftId("bench press")).ToString()),
            ("Parts[0].FirstPrSearch", "true"), ("Parts[0].Sets[0].Reps", "10"), ("Parts[0].Sets[0].Load", "20"), ("Parts[0].Sets[1].Reps", "3"), ("Parts[0].Sets[1].Load", "25"), ("Parts[0].Sets[1].Reserve", "1"));
        Assert.Equal(HttpStatusCode.Redirect, again.StatusCode);
        Assert.Equal(["0 10 20.00 ", "1 3 25.00 1"], await Sets());
        Assert.Equal(["true"], await Flags());
    }

    private async Task<(string Run, string Version, string Token)> Plan(HttpClient browser, string lift, bool search)
    {
        var fields = new List<(string, string)>
        {
            ("Date", LocalNow.AddMinutes(1).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)),
            ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "15"), ("Parts[0].Lift", (await LiftId(lift)).ToString()),
            ("Parts[0].Sets[0].Reps", "10"), ("Parts[0].Sets[0].Load", "20"), ("Parts[0].Sets[0].Warmup", "true"),
            ("Parts[0].Sets[1].Reps", "3"), ("Parts[0].Sets[1].Load", "25"),
        };
        if (search)
        {
            fields.Add(("Parts[0].FirstPrSearch", "true"));
        }

        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), [.. fields]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var run = $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run";
        var page = await (await browser.Get(run)).ReadHtml();
        return (run, page.QuerySelector("input[name=version]")!.GetAttribute("value")!, await browser.AntiforgeryToken(run));
    }

    private async Task<Guid> LiftId(string key)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == key).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<string>> Sets()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.SqlQueryRaw<string>(
            "SELECT concat(position, ' ', reps, ' ', load_kg, ' ', reps_in_reserve) AS \"Value\" FROM strength_sets ORDER BY position").ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<string>> Flags()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.SqlQueryRaw<string>(
            "SELECT first_pr_search::text AS \"Value\" FROM session_parts WHERE type = 'strength'").ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<string>> Records()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.SqlQueryRaw<string>(
            "SELECT concat(reps, ' ', load_kg) AS \"Value\" FROM rep_max_records ORDER BY load_kg").ToListAsync(TestContext.Current.CancellationToken);
    }
}
