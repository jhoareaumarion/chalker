using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #647, #704, ADR 0052: a benchmark dated later through the pages of #601 is a plan; it is an attempt once done.
public class PlanBenchmarkTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Form = "/sessions/new?benchmark=fran&version=rx";

    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    private static string Minute(DateTime at) => at.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    [Fact]
    public async Task The_steps_lead_back_one_by_one_and_carry_where_the_athlete_came_from()
    {
        var browser = await ChosenBrowser();
        foreach (var from in new[] { "", "from=sessions" })
        {
            string Carried(string url) => from.Length == 0 ? url : url + (url.Contains('?') ? "&" : "?") + from;
            async Task<IHtmlDocument> Open(string url) => await (await browser.Get(Carried(url))).ReadHtml();
            static string? Back(IHtmlDocument page) => page.QuerySelector("main .back-title a")!.GetAttribute("href");

            var catalogue = await Open("/sessions/benchmarks");
            Assert.Equal(Carried("/sessions/choose/wod"), Back(catalogue));
            Assert.Equal(Carried("/sessions/benchmarks/fran"), catalogue.QuerySelector("li[data-search] a")!.GetAttribute("href"));
            Assert.Equal(from.Length == 0 ? null : "sessions", catalogue.QuerySelector("form[data-benchmark-filter] input[name=from]")?.GetAttribute("value"));
            Assert.Equal(Carried("/sessions/benchmarks"), catalogue.QuerySelector("[data-filter-status] a")!.GetAttribute("href"));
            Assert.Equal(Carried("/sessions/benchmarks"), catalogue.QuerySelector("[data-filter-empty] a")!.GetAttribute("href"));

            Assert.Equal(Carried("/sessions/benchmarks"), Back(await Open("/sessions/benchmarks/fran")));
            var filled = await browser.Post(Carried("/sessions/benchmarks/fran"), await browser.AntiforgeryToken("/sessions/new"), ("version", "rx"));
            // The short pages (#797), whose arrow leads to the version, as that of the long form does.
            const string Filled = "/sessions/new/filled?benchmark=fran&version=rx";
            Assert.Equal(Carried("/sessions/benchmarks/fran?version=rx"), (await Open(Filled)).QuerySelector("[data-step=end] [data-back]")!.GetAttribute("href"));
            Assert.Equal(Carried(Filled), filled.Headers.Location!.OriginalString);
            Assert.Equal(Carried("/sessions/benchmarks/fran?version=rx"), Back(await Open(Form)));
            Assert.Equal(Carried("/sessions/benchmarks"), (await browser.Get(Carried("/sessions/new?benchmark=nope&version=rx"))).Headers.Location!.OriginalString);
        }
    }

    [Fact]
    public async Task The_form_is_filled_with_the_version_dated_now_whatever_the_old_plan_address_says()
    {
        var browser = await ChosenBrowser();

        foreach (var address in new[] { Form, "/sessions/new?plan=1&benchmark=fran&version=rx" })
        {
            var page = await (await browser.Get(address)).ReadHtml();

            Assert.Equal("Nouvelle séance · benchmark", page.QuerySelector("main .eyebrow")!.TextContent.Trim());
            Assert.Equal("Nouvelle séance", page.QuerySelector("main h1")!.TextContent.Trim());
            Assert.Equal(Minute(LocalNow), page.QuerySelector("input#date")!.GetAttribute("value"));
            Assert.Equal("Fran · Rx", page.QuerySelector("#partie-1 [data-benchmark-mark] strong")!.TextContent);
            Assert.Equal("12", page.QuerySelector("input#p1-cap-min")!.GetAttribute("value"));
            Assert.NotNull(page.QuerySelector("[data-when=past] input#p1-time-min"));
        }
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
        var catalogue = await (await browser.Get("/sessions/benchmarks")).ReadHtml();
        Assert.Empty(catalogue.QuerySelectorAll("a[href^='/sessions/benchmarks/fran'] .row-end .num"));
        var versions = await (await browser.Get("/sessions/benchmarks/fran")).ReadHtml();
        Assert.Equal(["Pas encore fait", "Pas encore fait", "Pas encore fait"], versions.QuerySelectorAll("fieldset .card .small:last-child").Select(s => s.TextContent));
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
        await browser.Post("/profile?handler=Sex", await browser.AntiforgeryToken("/profile"), ("Sex", "men"));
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
