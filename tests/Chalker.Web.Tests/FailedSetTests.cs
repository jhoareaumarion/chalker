using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #570, ADR 0045: a Force set said failed in the run is saved as failed, shown so, and never becomes a record.
public sealed class FailedSetTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    // Two warm-up sets, then three rising attempts of 1: the shape of the PR session page.
    private static readonly (string Reps, string Load, bool Warmup)[] Attempts =
        [("5", "50", true), ("3", "70", true), ("1", "100", false), ("1", "105", false), ("1", "107.5", false)];

    [Fact]
    public async Task The_run_page_offers_Echec_on_every_force_set_and_the_advice_on_the_attempts_of_a_PR_session_only()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (pr, _, _) = await Plan(browser, Attempts);
        var (ordinary, _, _) = await Plan(browser, [("5", "100", false), ("5", "100", false), ("5", "100", false)]);

        var attempt = await (await browser.Get(pr)).ReadHtml();
        var plain = await (await browser.Get(ordinary)).ReadHtml();

        Assert.Equal(["true", "true", "true", "true", "true"], attempt.QuerySelectorAll("[data-step]:not([data-kind=rest])").Select(s => s.GetAttribute("data-force")));
        Assert.Equal([true, true, false, false, false], attempt.QuerySelectorAll("[data-step]:not([data-kind=rest])").Select(s => s.GetAttribute("data-warmup") == "true"));
        Assert.Equal([false, false, true, true, true], attempt.QuerySelectorAll("[data-step]:not([data-kind=rest])").Select(s => s.GetAttribute("data-attempt") == "true"));
        Assert.All(plain.QuerySelectorAll("[data-step]"), s => Assert.Equal("true", s.GetAttribute("data-force")));
        Assert.All(plain.QuerySelectorAll("[data-step]"), s => Assert.False(s.GetAttribute("data-attempt") == "true"));
        Assert.Equal("Échec", attempt.QuerySelector("#run-fail")!.TextContent.Trim());
        Assert.Equal("180", attempt.QuerySelector("#run")!.GetAttribute("data-retry-rest"));
    }

    [Fact]
    public async Task A_failed_set_and_the_sets_that_followed_it_are_saved_in_order_and_only_the_one_lifted_is_a_record()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Plan(browser, Attempts);

        // 105 failed twice (a retry), then 102.5 done after it; 107.5 was never tried.
        var response = await browser.Post(run, token, ("version", version),
            ("results[0].Step", "0"), ("results[0].Reps", "5"), ("results[0].Load", "50"),
            ("results[1].Step", "1"), ("results[1].Reps", "3"), ("results[1].Load", "70"),
            ("results[2].Step", "2"), ("results[2].Reps", "1"), ("results[2].Load", "100"),
            ("results[3].Step", "3"), ("results[3].Reps", "1"), ("results[3].Load", "105"), ("results[3].Failed", "true"),
            ("results[4].Step", "3"), ("results[4].Extra", "true"), ("results[4].Reps", "1"), ("results[4].Load", "105"), ("results[4].Failed", "true"),
            ("results[5].Step", "3"), ("results[5].Extra", "true"), ("results[5].Reps", "1"), ("results[5].Load", "102.5"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(["0 5 50.00 1 0", "1 3 70.00 1 0", "2 1 100.00 0 0", "3 1 105.00 0 1", "4 1 105.00 0 1", "5 1 102.50 0 0"], await Sets());
        // The heaviest set lifted, not the failed 105.
        Assert.Equal(["1 102.50"], await Records());
        var card = await (await browser.Get(response.Headers.Location!.OriginalString)).ReadHtml();
        var failed = card.QuerySelectorAll("main ol.sets-view .tag-error");
        Assert.Equal(["Échec"], failed.Select(f => f.TextContent).Distinct());
        Assert.Equal(1, failed.Length);
        Assert.Contains("2 × 1 @ 105 kg", failed[0].ParentElement!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_plan_done_as_written_with_one_failed_set_is_not_kept_as_written()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Plan(browser, Attempts);

        var results = Attempts.SelectMany((s, i) => new[] { ($"results[{i}].Step", i.ToString(CultureInfo.InvariantCulture)), ($"results[{i}].Reps", s.Reps), ($"results[{i}].Load", s.Load) });
        await browser.Post(run, token, [("version", version), .. results, ("results[4].Failed", "true")]);

        Assert.Equal(["0", "0", "0", "0", "1"], (await Sets()).Select(s => s.Split(' ')[^1]));
        // 107.5 failed: the record is the 105 lifted.
        Assert.Equal(["1 105.00"], await Records());
    }

    [Fact]
    public async Task Correcting_the_session_in_the_form_keeps_a_failed_set_failed()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Plan(browser, Attempts);
        var saved = await browser.Post(run, token, ("version", version),
            ("results[0].Step", "0"), ("results[0].Reps", "5"), ("results[0].Load", "50"),
            ("results[1].Step", "2"), ("results[1].Reps", "1"), ("results[1].Load", "100"), ("results[1].Failed", "true"));
        var edit = Html.EditPath(saved.Headers.Location!.OriginalString);

        var form = await (await browser.Get(edit)).ReadHtml();

        Assert.Equal(["Parts[0].Sets[1].Failed"], form.QuerySelectorAll("input[name$='.Failed']").Select(i => i.GetAttribute("name")));
        var again = await browser.Post(edit, await browser.AntiforgeryToken(edit),
            ("Date", LocalNow.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", (await LiftId()).ToString()),
            ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "50"), ("Parts[0].Sets[0].Warmup", "true"), ("Parts[0].Sets[1].Reps", "1"), ("Parts[0].Sets[1].Load", "100"), ("Parts[0].Sets[1].Failed", "true"));
        Assert.Equal(HttpStatusCode.Redirect, again.StatusCode);
        Assert.Equal(["0 5 50.00 1 0", "1 1 100.00 0 1"], await Sets());
        Assert.Empty(await Records());
    }

    private async Task<(string Run, string Version, string Token)> Plan(HttpClient browser, (string Reps, string Load, bool Warmup)[] sets)
    {
        var fields = new List<(string, string)>
        {
            ("Date", LocalNow.AddMinutes(1).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)),
            ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", (await LiftId()).ToString()),
        };
        for (var i = 0; i < sets.Length; i++)
        {
            fields.Add(($"Parts[0].Sets[{i}].Reps", sets[i].Reps));
            fields.Add(($"Parts[0].Sets[{i}].Load", sets[i].Load));
            if (sets[i].Warmup)
            {
                fields.Add(($"Parts[0].Sets[{i}].Warmup", "true"));
            }
        }

        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), [.. fields]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var run = $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run";
        var page = await (await browser.Get(run)).ReadHtml();
        return (run, page.QuerySelector("input[name=version]")!.GetAttribute("value")!, await browser.AntiforgeryToken(run));
    }

    private async Task<Guid> LiftId()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == "back squat").Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<string>> Sets()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.SqlQueryRaw<string>(
            "SELECT concat(position, ' ', reps, ' ', load_kg, ' ', is_warmup::int, ' ', failed::int) AS \"Value\" FROM strength_sets ORDER BY position").ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<string>> Records()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.SqlQueryRaw<string>(
            "SELECT concat(reps, ' ', load_kg) AS \"Value\" FROM rep_max_records ORDER BY load_kg").ToListAsync(TestContext.Current.CancellationToken);
    }
}
