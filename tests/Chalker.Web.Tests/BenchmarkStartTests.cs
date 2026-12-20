using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #601, ADR 0047: start a session from a benchmark: the choice, the catalogue, the version, the filled form, the mark.
public class BenchmarkStartTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_catalogue_is_grouped_by_type_and_each_row_says_what_the_benchmark_is()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/benchmarks")).ReadHtml();

        Assert.Equal("Étape 1 sur 2", page.QuerySelector(".eyebrow")!.TextContent);
        Assert.Equal("Quel benchmark ?", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal(["For Time", "AMRAP", "EMOM"], page.QuerySelectorAll("section[data-filter-group] h2").Select(h => h.TextContent));
        Assert.Equal(14, page.QuerySelectorAll("li[data-search]:not([hidden])").Length);
        var fran = page.QuerySelector("li[data-search] a[href='/sessions/benchmarks/fran']")!;
        Assert.Equal("Fran", fran.QuerySelector(".row-title")!.TextContent);
        Assert.Equal("21-15-9 Thruster, Pull-up · cap 12 min", fran.QuerySelector(".row-main .small")!.TextContent);
        Assert.Equal("20 min : 5 Pull-up, 10 Push-up, 15 Air squat", page.QuerySelector("a[href='/sessions/benchmarks/cindy'] .row-main .small")!.TextContent);
        Assert.Equal("30 × 1 min : 5 Pull-up, 10 Push-up, 15 Air squat", page.QuerySelector("a[href='/sessions/benchmarks/chelsea'] .row-main .small")!.TextContent);
        Assert.True(page.QuerySelector("[data-filter-status]")!.HasAttribute("hidden"));
        Assert.Equal("search", page.QuerySelector("input#q")!.GetAttribute("type"));
        Assert.Equal("get", page.QuerySelector("form[data-benchmark-filter]")!.GetAttribute("method"));
    }

    [Theory]
    [InlineData("thruster", new[] { "fran", "jackie" }, "2 benchmarks sur 14 contiennent « thruster ».")]
    [InlineData("  ThRuSTer ", new[] { "fran", "jackie" }, "2 benchmarks sur 14 contiennent « ThRuSTer ».")]
    [InlineData("pull up", new[] { "fran", "jackie", "helen", "cindy", "chelsea", "murph" }, "6 benchmarks sur 14 contiennent « pull up ».")]
    [InlineData("ISABÈL", new[] { "isabel" }, "1 benchmark sur 14 contient « ISABÈL ».")]
    [InlineData("zzz", new string[0], "Aucun benchmark sur 14 ne contient « zzz ».")]
    public async Task The_filter_keeps_the_benchmarks_whose_name_or_movement_contains_the_text_without_a_script(string q, string[] keys, string said)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/benchmarks?q=" + Uri.EscapeDataString(q))).ReadHtml();

        Assert.Equal(keys.Order(), page.QuerySelectorAll("li[data-search]:not([hidden]) a").Select(a => a.GetAttribute("href")!.Split('/')[^1]).Order());
        var status = page.QuerySelector("[data-filter-status]")!;
        Assert.False(status.HasAttribute("hidden"));
        Assert.Equal(said, status.QuerySelector("[data-status-text]")!.TextContent);
        Assert.Equal("/sessions/benchmarks", status.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("Effacer le filtre", status.QuerySelector("a")!.TextContent);
        Assert.Equal(keys.Length == 0, !page.QuerySelector("[data-filter-empty]")!.HasAttribute("hidden"));
    }

    [Fact]
    public async Task Without_a_match_the_page_says_so_like_the_lifts()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/benchmarks?q=zzz")).ReadHtml();

        var empty = page.QuerySelector("[data-filter-empty]")!;
        Assert.Equal("Aucun benchmark trouvé", empty.QuerySelector("h2")!.TextContent);
        Assert.Equal("Effacer le filtre", empty.QuerySelector("a")!.TextContent);
        Assert.All(page.QuerySelectorAll("section[data-filter-group]"), g => Assert.True(g.HasAttribute("hidden")));
    }

    [Fact]
    public async Task Without_a_choice_the_version_step_asks_Homme_or_Femme_first_and_shows_no_load()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/benchmarks/fran")).ReadHtml();

        Assert.Equal("Étape 2 sur 2", page.QuerySelector(".eyebrow")!.TextContent);
        Assert.Equal("Fran", page.QuerySelector("main h1")!.TextContent);
        Assert.Equal("For Time · cap 12 min", page.QuerySelector("main p.muted")!.TextContent);
        Assert.Equal(["Homme", "Femme"], page.QuerySelectorAll(".seg label").Select(l => l.TextContent));
        Assert.Empty(page.QuerySelectorAll(".seg input:checked"));
        Assert.Equal(["Rx", "Scaled", "Beginner"], page.QuerySelectorAll("fieldset .card strong").Select(s => s.TextContent));
        Assert.Equal(["21-15-9 Thruster, Pull-up", "21-15-9 Thruster; 12-9-6 Pull-up", "21-15-9 Thruster, Ring row"], page.QuerySelectorAll("[data-version-text]").Select(s => s.TextContent));
        Assert.Equal("rx", page.QuerySelector("input[name=version]:checked")!.GetAttribute("value"));
        Assert.Equal(["Pas encore fait", "Pas encore fait", "Pas encore fait"], page.QuerySelectorAll("fieldset .card .small:last-child").Select(s => s.TextContent));
        Assert.Equal("Continuer", page.QuerySelector(".actionbar button")!.TextContent.Trim());
    }

    [Fact]
    public async Task Filling_without_a_choice_is_refused_under_the_bar_with_the_version_kept()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Post("/sessions/benchmarks/fran", await browser.AntiforgeryToken("/sessions/benchmarks/fran"), ("version", "scaled"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal("Choisis Homme ou Femme pour remplir les charges.", page.QuerySelector("#sex-err")!.TextContent);
        Assert.Equal("scaled", page.QuerySelector("input[name=version]:checked")!.GetAttribute("value"));
        Assert.Null(await StoredLoads("athlete-a"));
    }

    [Fact]
    public async Task Answering_on_the_version_step_keeps_the_choice_as_the_one_Profil_shows_and_leads_to_the_filled_form()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Post("/sessions/benchmarks/fran", await browser.AntiforgeryToken("/sessions/benchmarks/fran"), ("version", "scaled"), ("Sex", "women"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/sessions/new/filled?benchmark=fran&version=scaled", response.Headers.Location!.OriginalString);
        Assert.Equal(Sex.Women, await StoredLoads("athlete-a"));
        var profile = await (await browser.Get("/profile")).ReadHtml();
        Assert.Equal("women", profile.QuerySelector("input[name=Sex]:checked")!.GetAttribute("value"));
        var again = await (await browser.Get("/sessions/benchmarks/fran")).ReadHtml();
        Assert.Null(again.QuerySelector(".seg"));
    }

    [Fact]
    public async Task With_a_choice_the_cards_show_its_loads_and_say_where_to_change_it()
    {
        var browser = await ChosenBrowser("men");

        var page = await (await browser.Get("/sessions/benchmarks/fran")).ReadHtml();

        Assert.Null(page.QuerySelector(".seg"));
        Assert.Equal(["21-15-9 Thruster 43 kg, Pull-up", "21-15-9 Thruster 34 kg; 12-9-6 Pull-up", "21-15-9 Thruster 20 kg, Ring row"], page.QuerySelectorAll("[data-version-text]").Select(s => s.TextContent));
        var line = page.QuerySelector("main form > p.small")!;
        Assert.Equal("Charges des hommes, ton choix dans Profil.", line.TextContent);
        Assert.Equal("/profile", line.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("21-15-9 Thruster 29 kg, Pull-up", (await (await (await ChosenBrowser("women", "athlete-b")).Get("/sessions/benchmarks/fran")).ReadHtml()).QuerySelector("[data-version-text]")!.TextContent);
    }

    [Fact]
    public async Task An_unknown_benchmark_is_not_found()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get("/sessions/benchmarks/nope")).StatusCode);
    }

    // #797: the short pages, sent back as the script does when nothing but the score is given. Every version of the catalogue
    // opens there, and is still the benchmark as prescribed.
    [Fact]
    public async Task Every_version_opens_in_the_short_pages_and_is_saved_as_prescribed()
    {
        var browser = await ChosenBrowser("women");
        var catalogue = _app.Services.GetRequiredService<BenchmarkCatalogue>();
        var day = DateOnly.FromDateTime(_app.Time.GetUtcNow().UtcDateTime).AddDays(2);
        var opened = 0;
        foreach (var benchmark in catalogue.All)
        {
            foreach (var version in benchmark.Versions)
            {
                var path = $"/sessions/new/filled?benchmark={benchmark.Key}&version={BenchmarkCatalogue.Code(version.Level)}";
                var response = await browser.Get(path);
                Assert.Equal((path, HttpStatusCode.OK), (path, response.StatusCode));
                var form = (await response.ReadHtml()).QuerySelector("#steps-form")!;
                var fields = System.Text.Json.JsonElement.Parse(form.GetAttribute("data-session")!).GetProperty("parts")[0].GetProperty("fields").EnumerateArray().Select(f => ($"Parts[0].{f[0].GetString()}", f[1].GetString()!));
                var saved = await browser.Post(path, form.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!, [("Date", $"{day:yyyy-MM-dd}T18:30"), ("Steps", "{}"), .. fields]);
                Assert.Equal((path, HttpStatusCode.Redirect), (path, saved.StatusCode));
                var page = await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml();
                Assert.Contains(benchmark.Name, page.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
                Assert.Empty(page.QuerySelectorAll("main .tag-modified"));
                opened++;
            }
        }

        Assert.Equal(42, opened);
    }

    [Fact]
    public async Task The_short_pages_open_on_the_date_and_the_score_of_the_version()
    {
        var browser = await ChosenBrowser("men");

        var page = await (await browser.Get("/sessions/new/filled?benchmark=fran&version=rx&from=sessions")).ReadHtml();

        var form = page.QuerySelector("#steps-form")!;
        Assert.Equal("new", form.GetAttribute("data-edit"));
        var session = System.Text.Json.JsonElement.Parse(form.GetAttribute("data-session")!);
        Assert.Equal(("Benchmark · Fran · Rx", "end"), (session.GetProperty("title").GetString(), session.GetProperty("opens").GetString()));
        Assert.Equal("Fran · Rx", session.GetProperty("parts")[0].GetProperty("attempt").GetString());
        Assert.Equal("/sessions/benchmarks/fran?version=rx&from=sessions", page.QuerySelector("[data-step=end] [data-back]")!.GetAttribute("href"));
        Assert.Equal("0;url=/sessions/new?benchmark=fran&version=rx&from=sessions", page.QuerySelector("noscript meta")!.GetAttribute("content"));
        Assert.Contains("ta séance sera marquée « modifié »", page.QuerySelector("[data-attempt-hint]")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_form_is_filled_from_the_version_with_the_loads_of_the_choice()
    {
        var browser = await ChosenBrowser("men");

        var page = await (await browser.Get("/sessions/new?benchmark=fran&version=rx")).ReadHtml();

        Assert.Equal(["for_time"], page.PartTypes());
        Assert.Equal("12", page.QuerySelector("input#p1-cap-min")!.GetAttribute("value"));
        Assert.Equal("Benchmark", page.QuerySelector("#partie-1 .eyebrow")!.TextContent);
        Assert.Equal("Fran · Rx", page.QuerySelector("#partie-1 [data-benchmark-mark] strong")!.TextContent);
        Assert.Equal("fran", page.QuerySelector("input[name='Parts[0].BenchmarkKey']")!.GetAttribute("value"));
        Assert.Equal("rx", page.QuerySelector("input[name='Parts[0].BenchmarkVersion']")!.GetAttribute("value"));
        Assert.Equal(2, page.QuerySelectorAll("input[name^='Parts[0].Movements[']").Length);
        Assert.Equal(["21", "21"], page.QuerySelectorAll("input[name^='Parts[0].Reps[']").Select(r => r.GetAttribute("value")));
        Assert.Equal(["15", "9", "15", "9"], page.QuerySelectorAll("input[name^='Parts[0].MoreSets'][name$='.Reps']").Select(r => r.GetAttribute("value")));
        var loads = page.QuerySelectorAll("[name^='Parts[0].Qty'][name$='.Value']").Select(i => i.GetAttribute("value")).ToList();
        Assert.Contains("43", loads);
        Assert.DoesNotContain("29", loads);
    }

    [Fact]
    public async Task The_form_takes_the_womens_loads_for_a_woman_and_scaled_and_beginner_versions_differ()
    {
        var browser = await ChosenBrowser("women");

        var rx = await (await browser.Get("/sessions/new?benchmark=fran&version=rx")).ReadHtml();
        var beginner = await (await browser.Get("/sessions/new?benchmark=fran&version=beginner")).ReadHtml();

        Assert.Contains("29", rx.QuerySelectorAll("[name^='Parts[0].Qty'][name$='.Value']").Select(i => i.GetAttribute("value")));
        Assert.Contains("15", beginner.QuerySelectorAll("[name^='Parts[0].Qty'][name$='.Value']").Select(i => i.GetAttribute("value")));
        Assert.Equal("Fran · Beginner", beginner.QuerySelector("[data-benchmark-mark] strong")!.TextContent);
    }

    [Fact]
    public async Task The_text_of_the_version_fills_the_WOD_field()
    {
        var browser = await ChosenBrowser("men");
        var expected = _app.Services.GetRequiredService<BenchmarkCatalogue>().Find("karen")!.Version(BenchmarkLevel.Rx).Description!;

        var page = await (await browser.Get("/sessions/new?benchmark=karen&version=rx")).ReadHtml();

        Assert.Equal(expected, page.QuerySelector("textarea#p1-desc")!.TextContent.Trim());
    }

    [Fact]
    public async Task An_amrap_and_an_emom_are_filled_with_their_parameters()
    {
        var browser = await ChosenBrowser("men");

        var cindy = await (await browser.Get("/sessions/new?benchmark=cindy&version=rx")).ReadHtml();
        var chelsea = await (await browser.Get("/sessions/new?benchmark=chelsea&version=scaled")).ReadHtml();

        Assert.Equal(["amrap"], cindy.PartTypes());
        Assert.Equal("20", cindy.QuerySelector("input#p1-dur-min")!.GetAttribute("value"));
        Assert.Equal(["emom"], chelsea.PartTypes());
        Assert.Equal(("60", "30"), (chelsea.QuerySelector("input#p1-len")!.GetAttribute("value"), chelsea.QuerySelector("input#p1-count")!.GetAttribute("value")));
        // The lines of an EMOM are one interval: their sum is not the result, so none is proposed.
        var result = chelsea.QuerySelector("input#p1-totalreps")!;
        Assert.True(string.IsNullOrEmpty(result.GetAttribute("value")));
        Assert.Null(result.GetAttribute("data-sum"));
    }

    [Fact]
    public async Task Saving_an_emom_benchmark_without_a_result_is_refused_instead_of_taking_the_sum_of_one_interval()
    {
        var browser = await ChosenBrowser("men");

        var response = await SubmitAsShown(browser, "/sessions/new?benchmark=chelsea&version=rx", []);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.NotNull(page.QuerySelector("#p1-totalreps-err"));
        Assert.Equal("chelsea", page.QuerySelector("input[name='Parts[0].BenchmarkKey']")!.GetAttribute("value"));
    }

    [Fact]
    public async Task Without_a_choice_or_for_an_unknown_benchmark_the_address_leads_back_to_the_steps()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var unchosen = await browser.Get("/sessions/new?benchmark=fran&version=scaled");
        var unknown = await browser.Get("/sessions/new?benchmark=nope&version=rx");
        var noVersion = await browser.Get("/sessions/new?benchmark=fran");

        Assert.Equal("/sessions/benchmarks/fran?version=scaled", (await browser.Get("/sessions/new/filled?benchmark=fran&version=scaled")).Headers.Location!.OriginalString);
        Assert.Equal("/sessions/benchmarks", (await browser.Get("/sessions/new/filled?benchmark=nope&version=rx")).Headers.Location!.OriginalString);
        Assert.Equal("/sessions/benchmarks/fran?version=scaled", unchosen.Headers.Location!.OriginalString);
        Assert.Equal("/sessions/benchmarks", unknown.Headers.Location!.OriginalString);
        Assert.Equal("/sessions/benchmarks", noVersion.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task A_saved_done_session_holds_an_attempt_on_its_date_that_the_steps_then_show()
    {
        var browser = await ChosenBrowser("men");

        var response = await SubmitAsShown(browser, "/sessions/new?benchmark=fran&version=rx", new() { ["Date"] = "2026-12-03T18:30", ["Parts[0].TimeMin"] = "4", ["Parts[0].TimeSec"] = "31" });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var part = Assert.Single(await Marked("athlete-a"));
        Assert.Equal(("fran", BenchmarkLevel.Rx, new DateOnly(2026, 12, 3), 271), (part.BenchmarkKey, part.BenchmarkVersion, part.Date, part.Seconds));
        var catalogue = await (await browser.Get("/sessions/benchmarks")).ReadHtml();
        Assert.Equal("4:31 · Rx", catalogue.QuerySelector("a[href='/sessions/benchmarks/fran'] .row-end .num")!.TextContent);
        var versions = await (await browser.Get("/sessions/benchmarks/fran")).ReadHtml();
        Assert.Equal("Ton meilleur : 4:31 · 3 déc.", versions.QuerySelector("fieldset .card .num")!.TextContent);
        Assert.Equal("rx", versions.QuerySelector("input[name=version]:checked")!.GetAttribute("value"));
    }

    [Fact]
    public async Task The_mark_is_kept_through_a_failed_save_and_an_edit_and_dropped_when_the_type_is_changed()
    {
        var browser = await ChosenBrowser("men");
        var failed = await SubmitAsShown(browser, "/sessions/new?benchmark=fran&version=rx", new() { ["Parts[0].TimeMin"] = "x" });
        var again = await failed.ReadHtml();
        Assert.Equal(HttpStatusCode.OK, failed.StatusCode);
        Assert.Equal(("fran", "rx"), (again.QuerySelector("input[name='Parts[0].BenchmarkKey']")!.GetAttribute("value"), again.QuerySelector("input[name='Parts[0].BenchmarkVersion']")!.GetAttribute("value")));
        var saved = await SubmitAsShown(browser, "/sessions/new?benchmark=fran&version=rx", new() { ["Date"] = "2026-12-03T18:30", ["Parts[0].TimeMin"] = "4", ["Parts[0].TimeSec"] = "31" });
        var detail = saved.Headers.Location!.OriginalString;

        var edit = await (await browser.Get(Html.EditPath(detail))).ReadHtml();
        Assert.Equal("Fran · Rx", edit.QuerySelector("[data-benchmark-mark] strong")!.TextContent);
        var edited = await SubmitAsShown(browser, Html.EditPath(detail), new() { ["Parts[0].TimeSec"] = "50" });
        Assert.Equal(HttpStatusCode.Redirect, edited.StatusCode);
        var part = Assert.Single(await Marked("athlete-a"));
        Assert.Equal((("fran", BenchmarkLevel.Rx), 290), ((part.BenchmarkKey, part.BenchmarkVersion), part.Seconds));

        var retyped = await SubmitAsShown(browser, Html.EditPath(detail), new() { ["Parts[0].Type"] = "amrap", ["Parts[0].DurationMin"] = "12", ["Parts[0].Rounds"] = "5", ["Parts[0].ExtraReps"] = "3" });
        Assert.Equal(HttpStatusCode.Redirect, retyped.StatusCode);
        Assert.Empty(await Marked("athlete-a"));
    }

    [Fact]
    public async Task The_script_hides_the_mark_when_the_type_changes_by_giving_the_part_a_hint()
    {
        var browser = await ChosenBrowser("men");

        var page = await (await browser.Get("/sessions/new?benchmark=fran&version=rx")).ReadHtml();

        var box = page.QuerySelector("#partie-1 [data-benchmark]")!;
        Assert.Equal("for_time", box.GetAttribute("data-benchmark"));
        Assert.Equal("Cette partie n’est plus Fran · Rx : son type a changé.", box.QuerySelector("[data-benchmark-dropped]")!.TextContent);
        Assert.True(box.QuerySelector("[data-benchmark-dropped]")!.HasAttribute("hidden"));
    }

    [Fact]
    public async Task Another_part_can_be_added_and_the_session_is_still_one_attempt()
    {
        var browser = await ChosenBrowser("men");

        var saved = await SubmitAsShown(browser, "/sessions/new?benchmark=grace&version=scaled", new()
        {
            ["Date"] = "2026-12-03T18:30",
            ["Parts[0].TimeMin"] = "6",
            ["Parts[0].TimeSec"] = "10",
            ["Parts[1].Type"] = "free_form",
            ["Parts[1].Description"] = "Échauffement",
        });

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var part = Assert.Single(await Marked("athlete-a"));
        Assert.Equal(("grace", BenchmarkLevel.Scaled), (part.BenchmarkKey, part.BenchmarkVersion));
    }

    private async Task<HttpClient> ChosenBrowser(string loads, string subject = "athlete-a")
    {
        var browser = await _app.SignedInBrowser(subject == "athlete-a" ? StubUser.Member() : StubUser.Member(subject, subject));
        var token = await browser.AntiforgeryToken("/profile");
        await browser.Post("/profile?handler=Sex", token, ("Sex", loads));
        return browser;
    }

    /// <summary>The form as a browser would send it from <paramref name="path"/>, with some values replaced or added.</summary>
    private static async Task<HttpResponseMessage> SubmitAsShown(HttpClient browser, string path, Dictionary<string, string> overrides)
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
        return await browser.Post(path.Split('?')[0], await browser.AntiforgeryToken("/sessions/new"), [.. fields]);
    }

    private async Task<Sex?> StoredLoads(string subject)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Athletes.AsNoTracking().Where(a => a.Subject == subject).Select(a => a.Sex).SingleOrDefaultAsync(TestContext.Current.CancellationToken);
    }

    private sealed record MarkedPart(string BenchmarkKey, BenchmarkLevel BenchmarkVersion, DateOnly Date, int? Seconds);

    private async Task<List<MarkedPart>> Marked(string subject)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var athlete = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Athletes.AsNoTracking().Where(a => a.Subject == subject).Select(a => a.Id).SingleAsync(TestContext.Current.CancellationToken);
        await using var db = new ChalkerDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
        var sessions = await db.Sessions.Include(s => s.Parts).ToListAsync(TestContext.Current.CancellationToken);
        return [.. sessions.SelectMany(s => s.Parts.Where(p => p.BenchmarkKey != null).Select(p => new MarkedPart(p.BenchmarkKey!, p.BenchmarkVersion!.Value, s.PerformedOn, (p as ForTimePart)?.TimeSeconds)))];
    }
}
