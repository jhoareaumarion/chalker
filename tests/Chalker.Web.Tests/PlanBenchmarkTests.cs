using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #647, ADR 0049: plan a benchmark for a later day through the pages of #601 carried with plan=1; it is an attempt once done.
public class PlanBenchmarkTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Form = "/sessions/new?plan=1&benchmark=fran&version=rx";

    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    private static string Minute(DateTime at) => at.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    [Fact]
    public async Task The_catalogue_in_plan_mode_says_it_plans_leads_back_to_Quel_WOD_and_carries_plan_along()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/benchmarks?plan=1&q=thruster")).ReadHtml();

        Assert.Equal("Planifier · benchmark · étape 1 sur 2", page.QuerySelector(".eyebrow")!.TextContent);
        Assert.Equal("Quel benchmark ?", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal("Choisis le benchmark à planifier. Tu compareras ton résultat une fois la séance faite.", page.QuerySelector("main p.muted")!.TextContent);
        Assert.Equal("/sessions/plan/wod", page.QuerySelector(".back-title a")!.GetAttribute("href"));
        Assert.Equal("1", page.QuerySelector("form[data-benchmark-filter] input[name=plan]")!.GetAttribute("value"));
        Assert.All(page.QuerySelectorAll("li[data-search] a"), a => Assert.EndsWith("?plan=1", a.GetAttribute("href"), StringComparison.Ordinal));
        Assert.Equal(14, page.QuerySelectorAll("li[data-search]").Length);
        Assert.Equal("/sessions/benchmarks?plan=1", page.QuerySelector("[data-filter-status] a")!.GetAttribute("href"));
        Assert.Equal("/sessions/benchmarks?plan=1", page.QuerySelector("[data-filter-empty] a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task The_catalogue_without_plan_is_unchanged()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/benchmarks")).ReadHtml();

        Assert.Equal("Étape 1 sur 2", page.QuerySelector(".eyebrow")!.TextContent);
        Assert.Null(page.QuerySelector("input[name=plan]"));
        Assert.Equal("/sessions/benchmarks/fran", page.QuerySelector("li[data-search] a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task The_version_step_in_plan_mode_prepares_the_session_and_keeps_plan_through_a_refusal_and_to_the_form()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var page = await (await browser.Get("/sessions/benchmarks/fran?plan=1")).ReadHtml();

        Assert.Equal("Planifier · benchmark · étape 2 sur 2", page.QuerySelector(".eyebrow")!.TextContent);
        Assert.Equal("Préparer la séance", page.QuerySelector(".actionbar button")!.TextContent.Trim());
        Assert.Equal("1", page.QuerySelector("form input[name=plan]")!.GetAttribute("value"));
        Assert.Equal("/sessions/benchmarks?plan=1", page.QuerySelector(".back-title a")!.GetAttribute("href"));

        var token = await browser.AntiforgeryToken("/sessions/benchmarks/fran?plan=1");
        var refused = await (await browser.Post("/sessions/benchmarks/fran?plan=1", token, ("plan", "1"), ("version", "scaled"))).ReadHtml();
        Assert.Equal("Préparer la séance", refused.QuerySelector(".actionbar button")!.TextContent.Trim());
        Assert.Equal("1", refused.QuerySelector("form input[name=plan]")!.GetAttribute("value"));

        var filled = await browser.Post("/sessions/benchmarks/fran?plan=1", token, ("plan", "1"), ("version", "scaled"), ("BenchmarkLoads", "men"));
        Assert.Equal("/sessions/new?plan=1&benchmark=fran&version=scaled", filled.Headers.Location!.OriginalString);

        var done = await (await browser.Get("/sessions/benchmarks/fran")).ReadHtml();
        Assert.Equal("Remplir la séance", done.QuerySelector(".actionbar button")!.TextContent.Trim());
        Assert.Null(done.QuerySelector("input[name=plan]"));
    }

    [Fact]
    public async Task The_form_is_filled_with_the_version_in_plan_mode_dated_tomorrow_with_no_score()
    {
        var browser = await ChosenBrowser();

        var page = await (await browser.Get(Form)).ReadHtml();

        Assert.Equal("Planifier · benchmark", page.QuerySelector("main .eyebrow")!.TextContent.Trim());
        Assert.Equal("Planifier une séance", page.QuerySelector("main h1")!.TextContent.Trim());
        // #645: the back arrow goes to the version step of the benchmark, in plan mode, as the mockup shows.
        Assert.Equal("/sessions/benchmarks/fran?version=rx&plan=1", page.QuerySelector("main .back-title a")!.GetAttribute("href"));
        Assert.Equal(LocalNow.Date.AddDays(1).ToString("yyyy-MM-ddT00:00", CultureInfo.InvariantCulture), page.QuerySelector("input#date")!.GetAttribute("value"));
        Assert.Equal("Fran · Rx", page.QuerySelector("#partie-1 [data-benchmark-mark] strong")!.TextContent);
        Assert.Equal(("fran", "rx"), (page.QuerySelector("input[name='Parts[0].BenchmarkKey']")!.GetAttribute("value"), page.QuerySelector("input[name='Parts[0].BenchmarkVersion']")!.GetAttribute("value")));
        Assert.Equal("12", page.QuerySelector("input#p1-cap-min")!.GetAttribute("value"));
        Assert.Empty(page.QuerySelectorAll("input[name$='.Rounds'], input[name$='.Outcome'], input[name$='.TimeMin'], input[name$='.TotalReps']"));
        Assert.Equal("Planifier", page.QuerySelector(".actionbar button")!.TextContent.Trim());
    }

    [Fact]
    public async Task Without_a_choice_or_for_an_unknown_benchmark_the_plan_address_leads_back_to_the_plan_steps()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var unchosen = await browser.Get("/sessions/new?plan=1&benchmark=fran&version=scaled");
        var unknown = await browser.Get("/sessions/new?plan=1&benchmark=nope&version=rx");

        Assert.Equal("/sessions/benchmarks/fran?version=scaled&plan=1", unchosen.Headers.Location!.OriginalString);
        Assert.Equal("/sessions/benchmarks?plan=1", unknown.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Saved_it_is_a_plan_with_its_mark_and_no_score_that_is_no_attempt_and_shows_no_comparison_or_modified()
    {
        var browser = await ChosenBrowser();

        // A load changed against the version: « modifié » only once it is done.
        var saved = await Submit(browser, Form, new() { ["Date"] = Minute(LocalNow.Date.AddDays(3)), [await Thruster(browser)] = "35" });

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var detail = saved.Headers.Location!.OriginalString;
        var id = Html.SessionId(detail);
        Assert.Equal((true, "fran", "rx", null), await Stored(id));
        var page = await (await browser.Get(detail)).ReadHtml();
        Assert.Equal("Fran · Rx", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal("Planifiée", page.QuerySelector("main .stack-sm .tag")!.TextContent);
        Assert.Null(page.QuerySelector("main .tag-modified"));
        Assert.Empty(page.QuerySelectorAll("main .changed, main .alert-warn, main .score-hero"));
        Assert.Null(page.QuerySelector("main [data-comparison]"));
        // The card of the list is the planned list card, titled with its version.
        var card = (await (await browser.Get("/sessions")).ReadHtml()).QuerySelector("li.session-fold.planned")!;
        Assert.Equal("Fran · Rx", card.QuerySelector(".item-title a")!.FirstChild!.TextContent);
        Assert.Equal("Planifiée", card.QuerySelector(".tag")!.TextContent);
        Assert.Equal("Fran · Rx", card.QuerySelector(".part-label .part-kind")!.TextContent);
        Assert.Null(card.QuerySelector(".tag-modified"));
        Assert.Null(card.QuerySelector(".score-band .score"));
        // No attempt: the catalogue shows no result for Fran and the version step no best.
        var catalogue = await (await browser.Get("/sessions/benchmarks?plan=1")).ReadHtml();
        Assert.Empty(catalogue.QuerySelectorAll("a[href^='/sessions/benchmarks/fran'] .row-end .num"));
        var versions = await (await browser.Get("/sessions/benchmarks/fran")).ReadHtml();
        Assert.Equal(["Pas encore fait", "Pas encore fait", "Pas encore fait"], versions.QuerySelectorAll("fieldset .card .small:last-child").Select(s => s.TextContent));
    }

    [Fact]
    public async Task A_date_already_past_is_refused_in_plan_mode_and_the_mark_is_kept()
    {
        var browser = await ChosenBrowser();

        var refused = await Submit(browser, Form, new() { ["Date"] = Minute(LocalNow) });

        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        var page = await refused.ReadHtml();
        Assert.Equal(["#date"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("fran", page.QuerySelector("input[name='Parts[0].BenchmarkKey']")!.GetAttribute("value"));
        Assert.Equal("Planifier · benchmark", page.QuerySelector("main .eyebrow")!.TextContent.Trim());
    }

    [Fact]
    public async Task Validated_with_its_score_on_its_day_it_becomes_an_attempt_of_that_version_modified_when_changed()
    {
        var browser = await ChosenBrowser();
        // A minute apart: the catalogue shows the latest attempt, and two at the same minute have no order.
        var first = await Submit(browser, Form, new() { ["Date"] = Minute(LocalNow.AddMinutes(2)) });
        var asIs = first.Headers.Location!.OriginalString;
        var second = await Submit(browser, Form, new() { ["Date"] = Minute(LocalNow.AddMinutes(1)), [await Thruster(browser)] = "35" });
        var changed = second.Headers.Location!.OriginalString;
        Assert.Equal(HttpStatusCode.Redirect, second.StatusCode);
        _app.Time.Advance(TimeSpan.FromMinutes(3));

        var path = Html.EditPath(asIs);
        var valid = await Submit(browser, path, new() { ["Parts[0].Outcome"] = "finished", ["Parts[0].TimeMin"] = "4", ["Parts[0].TimeSec"] = "31" });
        var changedPath = Html.EditPath(changed);
        var validChanged = await Submit(browser, changedPath, new() { ["Parts[0].Outcome"] = "finished", ["Parts[0].TimeMin"] = "5", ["Parts[0].TimeSec"] = "0" });

        Assert.Equal(HttpStatusCode.Redirect, valid.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, validChanged.StatusCode);
        Assert.Equal((false, "fran", "rx", 271), await Stored(Html.SessionId(asIs)));
        var page = await (await browser.Get(asIs)).ReadHtml();
        // The comparison rightly marks the previous attempt, the changed one; nothing else is marked.
        Assert.DoesNotContain(page.QuerySelectorAll(".tag-modified"), t => t.Closest("[data-comparison]") is null);
        Assert.NotNull(page.QuerySelector("main .score-hero"));
        var modified = await (await browser.Get(changed)).ReadHtml();
        Assert.Equal("modifié", modified.QuerySelector(".back-title .tag-modified")!.TextContent);
        Assert.Equal(["35 kg"], modified.QuerySelectorAll(".changed").Select(c => c.TextContent));
        var catalogue = await (await browser.Get("/sessions/benchmarks")).ReadHtml();
        Assert.Equal("4:31 · Rx", catalogue.QuerySelector("a[href='/sessions/benchmarks/fran'] .row-end .num")!.TextContent);
    }

    [Fact]
    public async Task Lancer_runs_a_planned_benchmark_and_its_score_at_the_end_makes_it_an_attempt()
    {
        var browser = await ChosenBrowser();
        var saved = await Submit(browser, Form, new() { ["Date"] = Minute(LocalNow.AddMinutes(1)) });
        var detail = saved.Headers.Location!.OriginalString;
        _app.Time.Advance(TimeSpan.FromMinutes(2));

        var card = await (await browser.Get(detail)).ReadHtml();
        var run = $"{detail}/run";
        Assert.Equal(run, card.QuerySelector("main .run-chip")!.GetAttribute("href"));
        var page = await (await browser.Get(run)).ReadHtml();
        var score = page.QuerySelector("#run-score [data-score]")!;
        Assert.Equal("fortime", page.QuerySelector("li[data-part]")!.GetAttribute("data-wod"));
        Assert.Equal(["finished", "capped"], score.QuerySelectorAll("input[name='scores[0].Outcome']").Select(i => i.GetAttribute("value")));

        var version = page.QuerySelector("input[name=version]")!.GetAttribute("value")!;
        var finished = await browser.Post(run, await browser.AntiforgeryToken(run), ("version", version), ("results[0].Step", "0"), ("scores[0].Outcome", "finished"), ("scores[0].TimeMin", "4"), ("scores[0].TimeSec", "31"));

        Assert.Equal(HttpStatusCode.Redirect, finished.StatusCode);
        Assert.Equal((false, "fran", "rx", 271), await Stored(Html.SessionId(detail)));
    }

    private async Task<HttpClient> ChosenBrowser()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await browser.Post("/profile?handler=BenchmarkLoads", await browser.AntiforgeryToken("/profile"), ("BenchmarkLoads", "men"));
        return browser;
    }

    /// <summary>The name of the field of the Thruster's load of the filled form (43 kg for Rx).</summary>
    private static async Task<string> Thruster(HttpClient browser)
    {
        var page = await (await browser.Get(Form)).ReadHtml();
        return page.QuerySelectorAll("[name^='Parts[0].Qty'][name$='.Value']").First(i => i.GetAttribute("value") == "43").GetAttribute("name")!;
    }

    /// <summary>The form of <paramref name="path"/> as a browser sends it, some values replaced or added, posted to the same address.</summary>
    private static async Task<HttpResponseMessage> Submit(HttpClient browser, string path, Dictionary<string, string> overrides)
    {
        var page = await (await browser.Get(path)).ReadHtml();
        var fields = new List<(string Name, string Value)>();
        foreach (var element in page.QuerySelectorAll("form#session-form input[name], form#session-form textarea[name], form#session-form select[name]"))
        {
            var name = element.GetAttribute("name")!;
            switch (element)
            {
                case IHtmlInputElement { Type: "radio" } radio when !radio.IsChecked:
                case IHtmlInputElement { Type: "checkbox" } box when !box.IsChecked:
                case IHtmlInputElement { Type: "hidden" } when name == "__RequestVerificationToken":
                    break;
                case IHtmlInputElement input:
                    fields.Add((name, input.Value));
                    break;
                case IHtmlTextAreaElement area:
                    fields.Add((name, area.Value));
                    break;
                case IHtmlSelectElement select:
                    fields.Add((name, select.Value!));
                    break;
            }
        }

        fields = [.. fields.Where(f => !overrides.ContainsKey(f.Name)), .. overrides.Select(o => (o.Key, o.Value))];
        return await browser.Post(path, await browser.AntiforgeryToken(path), [.. fields]);
    }

    /// <summary>Whether the session is a plan, the mark of its part and its time in seconds.</summary>
    private async Task<(bool Planned, string? Key, string? Version, int? Seconds)> Stored(string id)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var session = await db.Sessions.IgnoreQueryFilters().Include(s => s.Parts).SingleAsync(s => s.Id == Guid.Parse(id), TestContext.Current.CancellationToken);
        var part = Assert.IsType<ForTimePart>(Assert.Single(session.Parts));
        return (session.IsPlanned, part.BenchmarkKey, part.BenchmarkVersion is { } v ? BenchmarkCatalogue.Code(v) : null, part.TimeSeconds);
    }
}
