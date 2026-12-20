using System.Globalization;
using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #745, ADR 0053: a Force part entered step by step keeps the % of 1RM prescribed beside the load lifted, and every other
// way to read, correct, redo or run it keeps it too. The steps themselves are tested in a browser (Chalker.E2E.Tests/StepsTests.cs).
public sealed class ForceStepsTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_page_gives_the_script_the_1rm_of_each_lift_to_work_a_load_out_from_a_percent()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, await LiftId("back squat"), 1, "140", "2026-11-01");
        await Record(browser, await LiftId("front squat"), 3, "112", "2026-11-01");
        await Record(browser, await LiftId("clean"), 1, "100", "2026-11-01");

        var page = await (await browser.Get("/sessions/new/steps")).ReadHtml();

        (string?, string?, string?) Tile(string name) => page.QuerySelector($"[data-group] [data-name='{name}']") is { } t ? (t.GetAttribute("data-lift"), t.GetAttribute("data-max"), t.GetAttribute("data-estimated")) : (null, null, null);
        Assert.Equal(("1", "140", ""), Tile("Back squat"));
        // A 3RM of 112 is a 1RM of 123.2, shown to 0.5 kg and marked as estimated, as everywhere (ADR 0020).
        Assert.Equal(("1", "123", "1"), Tile("Front squat"));
        // Converted from the clean, 100 × 0.85.
        Assert.Equal(("1", "85", "1"), Tile("Power clean"));
        Assert.Equal(("1", "", ""), Tile("Strict press"));
        Assert.Equal(("", "", ""), Tile("Burpee"));
        Assert.Equal(["amrap", "emom", "for_time", "strength", "accessory", "rest", "free_form"], page.QuerySelectorAll("[data-type]").Select(t => t.GetAttribute("data-type")));
        Assert.Equal("Force", page.QuerySelector("[data-type=strength] .pick-name")!.TextContent);
        Assert.Equal(["20", "1", "150"], [page.QuerySelector("#steps-form")!.GetAttribute("data-max-sets")!, page.QuerySelector("#steps-form")!.GetAttribute("data-min-percent")!, page.QuerySelector("#steps-form")!.GetAttribute("data-max-percent")!]);
    }

    [Fact]
    public async Task A_refused_post_still_gives_the_1rms_and_names_the_set_of_a_wrong_percent()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, await LiftId("back squat"), 1, "140", "2026-11-01");

        var page = await (await Post(browser, "/sessions/new/steps", [.. await Force("2026-12-03T18:30", ("5", "90", "75"), ("5", "90", "200")), ("Steps", "{}")])).ReadHtml();

        var error = Assert.Single(page.QuerySelectorAll("[data-refused] li"));
        Assert.Equal(("p1-s2-pct", "Le pourcentage du 1RM est un nombre entier, de 1 à 150."), (error.GetAttribute("data-field"), error.TextContent));
        Assert.Equal("140", page.QuerySelector("[data-group] [data-name='Back squat']")!.GetAttribute("data-max"));
        Assert.Equal(0, await Query(db => db.Sessions.IgnoreQueryFilters().CountAsync()));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("121")]
    [InlineData("500")]
    public async Task A_time_cap_outside_1_to_120_minutes_is_refused_and_names_its_field(string minutes)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var fields = (await Force("2026-12-03T18:30", ("5", "90", "75"))).Select(f => f.Item1 == "Parts[0].ForceCapMin" ? (f.Item1, minutes) : f);

        var page = await (await Post(browser, "/sessions/new/steps", [.. fields, ("Steps", "{}")])).ReadHtml();

        var error = Assert.Single(page.QuerySelectorAll("[data-refused] li"));
        Assert.Equal(("p1-fcap-min", "Le time cap va de 1 à 120 min."), (error.GetAttribute("data-field"), error.TextContent));
        Assert.Equal(0, await Query(db => db.Sessions.IgnoreQueryFilters().CountAsync()));
    }

    [Fact]
    public async Task A_force_part_is_saved_with_its_percents_and_its_prs_come_from_the_loads_lifted()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", await Force("2026-12-03T18:30", ("5", "90", "75"), ("5", "90", "75"), ("3", "102.5", "85"), ("1", "130", "")));

        Assert.Equal(["5 × 90 @75", "5 × 90 @75", "3 × 102.5 @85", "1 × 130 @"], await Stored());
        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal(["2 × 5 @ 90 kg · 75 %", "1 × 3 @ 102,5 kg · 85 %", "1 × 1 @ 130 kg"], page.QuerySelectorAll("main ol.sets-view li").Select(Said));
        Assert.Equal("Force 15′", page.QuerySelector("main section.card h2.part-label")!.TextContent);
        // No score is asked of a Force part (owner, 2026-12-19), and the records follow the load lifted, never the %.
        Assert.Null((await (await browser.Get("/sessions")).ReadHtml()).QuerySelector("main .session-fold-lines .parts-summary-score"));
        Assert.Equal(["1 × 130", "3 × 102.5", "5 × 90"], await Query(async db => (await db.RepMaxRecords.IgnoreQueryFilters().OrderBy(r => r.Reps).ToListAsync()).Select(r => string.Create(CultureInfo.InvariantCulture, $"{r.Reps} × {r.LoadKg:0.##}")).Order().ToList()));
    }

    [Fact]
    public async Task A_part_saved_before_has_no_percent_and_is_read_and_edited_as_before()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", await Force("2026-12-03T18:30", ("5", "100", ""), ("5", "100", "")), steps: false);

        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal(["2 × 5 @ 100 kg"], page.QuerySelectorAll("main ol.sets-view li").Select(Said));
        var edit = await (await browser.Get(Html.EditPath(card))).ReadHtml();
        Assert.Empty(edit.QuerySelectorAll("#session-form [data-set-percent]"));
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, Html.EditPath(card), Fields(edit))).StatusCode);
        Assert.Equal(["5 × 100 @", "5 × 100 @"], await Stored());
    }

    [Fact]
    public async Task The_edit_form_opens_a_force_part_of_the_steps_and_saves_it_without_losing_a_percent()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", await Force("2026-12-03T18:30", ("5", "90", "75"), ("3", "102.5", "85"), ("1", "130", "")));

        var edit = await (await browser.Get(Html.EditPath(card))).ReadHtml();

        Assert.Equal(["75", "85"], edit.QuerySelectorAll("#session-form input[data-set-percent]").Select(i => i.GetAttribute("value")));
        Assert.Equal("15", edit.QuerySelector("#p1-fcap-min")!.GetAttribute("value"));
        // Corrected there: the load is the athlete's to change, the % stays as prescribed.
        var fields = Fields(edit).Select(f => f.Item1 == "Parts[0].Sets[0].Load" ? (f.Item1, "92,5") : f).ToArray();
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, Html.EditPath(card), fields)).StatusCode);
        Assert.Equal(["5 × 92.5 @75", "3 × 102.5 @85", "1 × 130 @"], await Stored());
    }

    [Fact]
    public async Task Redoing_the_session_another_day_keeps_the_percents_and_a_wrong_one_is_refused_in_the_form()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", await Force("2026-12-03T18:30", ("5", "90", "75"), ("3", "102.5", "85")));

        var form = await (await browser.Get($"/sessions/new?from={Html.SessionId(card)}")).ReadHtml();

        Assert.Equal(["75", "85"], form.QuerySelectorAll("#session-form input[data-set-percent]").Select(i => i.GetAttribute("value")));
        var date = form.QuerySelector("input#date")!.GetAttribute("value")!;
        var again = await Post(browser, "/sessions/new", [.. Fields(form).Where(f => f.Item1 != "Date"), ("Date", date)]);
        Assert.Equal(HttpStatusCode.Redirect, again.StatusCode);
        Assert.Equal(["75", "85", "75", "85"], await Query(async db => (await db.StrengthSets.IgnoreQueryFilters().ToListAsync()).OrderBy(s => s.PartId).ThenBy(s => s.Position).Select(s => s.PrescribedPercent?.ToString(CultureInfo.InvariantCulture)).ToList())!);
    }

    [Fact]
    public async Task A_planned_force_part_keeps_its_percents_through_its_run_and_its_validation()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var soon = TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow().AddMinutes(1), Paris).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
        var card = await Save(browser, soon, await Force(soon, ("5", "90", "75"), ("5", "90", "75"), ("3", "102.5", "85")));
        var plan = await (await browser.Get(Html.EditPath(card))).ReadHtml();
        Assert.Equal(["75", "75", "85"], plan.QuerySelectorAll("#session-form input[data-set-percent]").Select(i => i.GetAttribute("value")));

        var run = $"/sessions/{Html.SessionId(card)}/run";
        var page = await (await browser.Get(run)).ReadHtml();
        Assert.Equal(3, page.QuerySelectorAll("[data-step]").Length);
        var version = page.QuerySelector("input[name=version]")!.GetAttribute("value")!;
        var started = _app.Time.GetUtcNow().ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        var done = await Post(browser, run, ("version", version), ("startedAt", started),
            ("results[0].Step", "0"), ("results[0].Reps", "5"), ("results[0].Load", "90"),
            ("results[1].Step", "1"), ("results[1].Reps", "4"), ("results[1].Load", "87.5"),
            ("results[2].Step", "2"), ("results[2].Reps", "3"), ("results[2].Load", "100"));

        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);
        // The % was prescribed; what was lifted is the load, and the records follow it.
        Assert.Equal(["5 × 90 @75", "4 × 87.5 @75", "3 × 100 @85"], await Stored());
        Assert.Contains("3 × 100", string.Join('|', await Query(async db => (await db.RepMaxRecords.IgnoreQueryFilters().ToListAsync()).Select(r => string.Create(CultureInfo.InvariantCulture, $"{r.Reps} × {r.LoadKg:0.##}")).ToList())!), StringComparison.Ordinal);
    }

    // A set group as the card says it, without its PR tag and its effort pill.
    private static string Said(AngleSharp.Dom.IElement item)
    {
        var copy = (AngleSharp.Dom.IElement)item.Clone(true);
        foreach (var extra in copy.QuerySelectorAll(".tag-pr, .effort").ToList())
        {
            extra.Remove();
        }

        return copy.TextContent.Replace('\u00a0', ' ').Trim();
    }

    // The fields as the script writes them for one lift of a Force part: one set per set of each line.
    private async Task<(string, string)[]> Force(string date, params (string Reps, string Load, string Percent)[] sets)
    {
        var squat = await LiftId("back squat");
        List<(string, string)> fields = [("Date", date), ("Notes", ""), ("Rpe", ""), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "15"), ("Parts[0].Lifts[0]", squat.ToString())];
        foreach (var (i, (reps, load, percent)) in sets.Index())
        {
            fields.AddRange([($"Parts[0].Sets[{i}].Lift", "0"), ($"Parts[0].Sets[{i}].Reps", reps), ($"Parts[0].Sets[{i}].Load", load)]);
            if (percent.Length > 0)
            {
                fields.Add(($"Parts[0].Sets[{i}].Percent", percent));
            }
        }

        return [.. fields];
    }

    // What the steps post, or with `steps` false what the session form posts: the same fields, without the script's own.
    private static async Task<string> Save(HttpClient browser, string date, (string, string)[] fields, bool steps = true)
    {
        var path = steps ? "/sessions/new/steps" : "/sessions/new";
        var saved = await Post(browser, path, [.. fields.Where(f => f.Item1 != "Date"), ("Date", date), .. steps ? [("Steps", "{}")] : Array.Empty<(string, string)>()]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        return saved.Headers.Location!.OriginalString;
    }

    private static async Task<HttpResponseMessage> Post(HttpClient browser, string path, params (string, string)[] fields) =>
        await browser.Post(path, await browser.AntiforgeryToken(path), fields);

    private static async Task Record(HttpClient browser, Guid lift, int reps, string load, string date)
    {
        var response = await Post(browser, "/prs/new", ("Lift", lift.ToString()), ("Reps", reps.ToString(CultureInfo.InvariantCulture)), ("Load", load), ("Date", date), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private Task<Guid> LiftId(string nameKey) => Query(db => db.Movements.Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync());

    // "5 × 90 @75": reps, load and % of each set, in order.
    private Task<List<string>> Stored() => Query(async db => (await db.StrengthSets.IgnoreQueryFilters().ToListAsync()).OrderBy(s => s.PartId).ThenBy(s => s.Position)
        .Select(s => string.Create(CultureInfo.InvariantCulture, $"{s.Reps} × {s.LoadKg:0.##} @{s.PrescribedPercent}")).ToList());

    private async Task<T> Query<T>(Func<ChalkerDbContext, Task<T>> query)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }

    // What a browser without script posts of the form.
    private static (string, string)[] Fields(IHtmlDocument page) =>
    [
        .. page.QuerySelectorAll("#session-form [name]").Where(f => !f.HasAttribute("disabled") && f.Closest("template, fieldset[disabled]") is null && f.GetAttribute("name") != "__RequestVerificationToken").SelectMany(f => f switch
        {
            IHtmlInputElement { Type: "radio" or "checkbox", IsChecked: false } => [],
            IHtmlInputElement input => [(input.Name!, input.Value ?? "")],
            IHtmlSelectElement select => [(select.Name!, select.Value ?? "")],
            IHtmlTextAreaElement area => [(area.Name!, area.Value ?? "")],
            _ => Array.Empty<(string, string)>(),
        }),
    ];
}
