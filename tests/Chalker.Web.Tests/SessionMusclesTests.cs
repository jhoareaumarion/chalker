using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #61: see which muscles a session worked.
public class SessionMusclesTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_detail_shows_one_map_with_the_muscles_of_the_whole_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await Log(browser, await SampleSession());

        var page = await (await browser.Get(detail)).ReadHtml();

        var card = Assert.Single(page.QuerySelectorAll("main section.lift-anatomy"));
        Assert.Equal("Muscles sollicités", card.QuerySelector("h2")!.TextContent);
        Assert.Equal(
            ["Principaux: Fessiers", "Secondaires: Quadriceps, ischio-jambiers, lombaires, grand dorsal, trapèzes, pectoraux, épaules, biceps, triceps", "En soutien: Abdominaux, avant-bras"],
            card.QuerySelectorAll(".muscle-levels > div").Select(d => $"{d.QuerySelector("dt")!.TextContent}: {d.QuerySelector("dd")!.TextContent}"));
        Assert.EndsWith("Indicatif, d'après des études d'électromyographie.", card.QuerySelector("p.muted")!.TextContent, StringComparison.Ordinal);
        var map = card.QuerySelector("svg.bodymap")!;
        Assert.Equal("true", map.GetAttribute("aria-hidden"));
        Assert.Equal("2", map.QuerySelector("#s1-erector-spinae-right")!.GetAttribute("data-intensity"));
        Assert.Equal("2", map.QuerySelector("#s1-triceps-right")!.GetAttribute("data-intensity"));
        Assert.True(card.CompareDocumentPosition(page.QuerySelectorAll("main .session-fold-body > section:not(.lift-anatomy)")[^1]) == AngleSharp.Dom.DocumentPositions.Preceding);
    }

    [Fact]
    public async Task Five_hard_sets_of_a_lift_make_its_principal_muscles_principal()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await Log(browser, await Squats(sets: 5, load: "80"));

        Assert.Equal(["Principaux: Quadriceps, fessiers", "En soutien: Ischio-jambiers, lombaires"], await Levels(browser, detail));
    }

    // ADR 0020: a set far from failure counts a quarter.
    [Fact]
    public async Task Sets_that_are_light_for_my_record_count_for_less()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/prs/new");
        var saved = await browser.Post("/prs/new", token, ("Lift", await Id("back squat")), ("Reps", "1"), ("Load", "200"), ("Date", "2026-12-01"), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var detail = await Log(browser, await Squats(sets: 5, load: "40"));

        Assert.Equal(["En soutien: Quadriceps, fessiers"], await Levels(browser, detail));
    }

    [Fact]
    public async Task A_warm_up_set_is_marked_and_does_not_count()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await Log(browser, [.. await Squats(sets: 5, load: "80"), ("Parts[0].Sets[0].Warmup", "true")]);

        var page = await (await browser.Get(detail)).ReadHtml();

        Assert.Contains("(éch.)", page.QuerySelector("main .sets-view")!.TextContent, StringComparison.Ordinal);
        Assert.Equal(["Secondaires: Quadriceps, fessiers", "En soutien: Ischio-jambiers, lombaires"], await Levels(browser, detail));
        var form = await (await browser.Get(Html.EditPath(detail))).ReadHtml();
        Assert.Single(form.QuerySelectorAll("input[name$='.Warmup'][checked]"));
    }

    [Fact]
    public async Task A_warm_up_part_is_tagged_and_does_not_count()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await Log(browser, [.. await Squats(sets: 5, load: "80"), ("Parts[0].Warmup", "true")]);

        var page = await (await browser.Get(detail)).ReadHtml();

        Assert.Contains("échauffement", page.QuerySelector("main .session-fold-body > section:not(.lift-anatomy) h3.session-fold-part")!.TextContent, StringComparison.Ordinal);
        Assert.Null(page.QuerySelector("main .lift-anatomy"));
    }

    // ADR 0028: the controls of a part show for the types that can be a warm-up only, by the style sheet.
    [Fact]
    public async Task The_form_keeps_the_warm_up_controls_to_the_strength_and_renfo_types()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await Log(browser, [("Parts[0].Type", "accessory"), ("Parts[0].Movements[0]", await Id("walking lunge")), ("Parts[0].Reps[0]", "10")]);

        var form = await (await browser.Get(Html.EditPath(detail))).ReadHtml();

        var boxes = form.QuerySelectorAll("input[type='checkbox'][name$='.Warmup']");
        // The part's box, the set of its movement line, and the set of the Force fields, which show for Force only.
        Assert.Equal(3, boxes.Length);
        Assert.All(boxes, b => Assert.NotNull(b.Closest(".if-warmable, .if-strength")));
        var css = await (await browser.Get("/css/chalker.css")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains(".part-typed:not(:has(.t-strength:checked, .t-accessory:checked)) .if-warmable", css, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("amrap")]
    [InlineData("for_time")]
    [InlineData("emom")]
    public async Task A_flagged_wod_shows_no_warm_up_mark_and_counts_in_full(string type)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        (string, string)[] wod =
        [
            ("Parts[0].Type", type), ("Parts[0].Description", "x"), ("Parts[0].DurationMin", "20"), ("Parts[0].Rounds", "3"),
            ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "20"), ("Parts[0].IntervalCount", "20"), ("Parts[0].TotalReps", "100"),
            ("Parts[0].Movements[0]", await Id("air squat")), ("Parts[0].Reps[0]", "10"), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Value", ""),
        ];
        var flagged = await Log(browser, [.. wod, ("Parts[0].Warmup", "true"), ("Parts[0].Qty[0].Warmup", "true")]);
        var plain = await Log(browser, wod);

        var page = await (await browser.Get(flagged)).ReadHtml();

        Assert.DoesNotContain("éch", page.QuerySelector("main .session-fold-body > section:not(.lift-anatomy)")!.TextContent, StringComparison.OrdinalIgnoreCase);
        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.All(list.QuerySelectorAll("main .session-fold-lines"), l => Assert.DoesNotContain("éch", l.TextContent, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(["Principaux: Quadriceps, fessiers"], (await Levels(browser, flagged)).Take(1));
        Assert.Equal(await Levels(browser, plain), await Levels(browser, flagged));
    }

    [Fact]
    public async Task A_warm_up_renfo_is_tagged_and_does_not_count()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await Log(browser, [
            ("Parts[0].Type", "accessory"), ("Parts[0].Movements[0]", await Id("air squat")), ("Parts[0].Reps[0]", "10"), ("Parts[0].Warmup", "true")]);

        var page = await (await browser.Get(detail)).ReadHtml();

        Assert.Contains("échauffement", page.QuerySelector("main .session-fold-body h3.session-fold-part")!.TextContent, StringComparison.Ordinal);
        Assert.Null(page.QuerySelector("main .lift-anatomy"));
    }

    // ADR 0028: the switch can still turn the feature off. A flag saved earlier is then ignored, but kept for later.
    [Fact]
    public async Task With_the_feature_off_no_warm_up_is_offered_shown_or_left_out_but_a_saved_flag_is_kept()
    {
        _app.Settings["Chalker:Features:Warmup"] = "false";
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var form = await (await browser.Get("/sessions/new")).ReadHtml();
        Assert.Null(form.QuerySelector("input[type='checkbox'][name$='.Warmup']"));

        var flagged = await Log(browser, [.. await Squats(sets: 5, load: "80"), ("Parts[0].Warmup", "true"), ("Parts[0].Sets[0].Warmup", "true")]);
        var plain = await Log(browser, await Squats(sets: 5, load: "80"));

        var page = await (await browser.Get(flagged)).ReadHtml();
        Assert.DoesNotContain("éch", page.QuerySelector("main .session-fold-body > section:not(.lift-anatomy)")!.TextContent, StringComparison.OrdinalIgnoreCase);
        // The first set is a record (#545): its mark and pill are not the set.
        Assert.Equal(["5 × 5 @ 80 kg"], page.QuerySelectorAll("main ol.sets-view li").Select(l => l.QuerySelector("span")!.FirstChild!.TextContent.Trim()));
        Assert.Equal(await Levels(browser, plain), await Levels(browser, flagged));
        var edit = await (await browser.Get(Html.EditPath(flagged))).ReadHtml();
        Assert.Equal(2, edit.QuerySelectorAll("input[type='hidden'][name$='.Warmup'][value='true']").Length);
    }

    [Fact]
    public async Task Without_movements_with_levels_there_is_no_map()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var added = await AddMovement("Sandbag carry");
        var detail = await Log(browser, [
            ("Parts[0].Type", "free_form"), ("Parts[0].Description", "Mobilité"),
            ("Parts[1].Type", "amrap"), ("Parts[1].DurationMin", "10"), ("Parts[1].Description", "x"), ("Parts[1].Rounds", "3"), ("Parts[1].Movements[0]", added)]);

        var page = await (await browser.Get(detail)).ReadHtml();

        Assert.Null(page.QuerySelector("main .lift-anatomy"));
        Assert.Contains("Sandbag carry", page.QuerySelector("main .session-fold-body")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_map_is_recalculated_after_an_edit()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await Log(browser, [("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lift", await Id("back squat")), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "80")]);

        var response = await Log(browser, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "10"), ("Parts[0].Description", "x"), ("Parts[0].Rounds", "3"), ("Parts[0].Movements[0]", await Id("pull-up"))], Html.EditPath(detail));

        Assert.Equal(detail, response);
        var principal = (await (await browser.Get(detail)).ReadHtml()).QuerySelector("main .muscle-levels dd")!.TextContent;
        Assert.Equal("Grand dorsal, biceps", principal);
    }

    private async Task<(string, string)[]> Squats(int sets, string load) =>
    [
        ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lift", await Id("back squat")),
        .. Enumerable.Range(0, sets).SelectMany(i => new[] { ($"Parts[0].Sets[{i}].Reps", "5"), ($"Parts[0].Sets[{i}].Load", load) }),
    ];

    private static async Task<IEnumerable<string>> Levels(HttpClient browser, string detail) =>
        [.. (await (await browser.Get(detail)).ReadHtml()).QuerySelectorAll("main .muscle-levels > div")
            .Select(d => $"{d.QuerySelector("dt")!.TextContent}: {d.QuerySelector("dd")!.TextContent}")];

    private async Task<(string, string)[]> SampleSession() =>
    [
        ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lift", await Id("back squat")), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "80"),
        ("Parts[1].Type", "emom"), ("Parts[1].IntervalCount", "10"), ("Parts[1].Description", "3 power cleans"), ("Parts[1].TotalReps", "100"), ("Parts[1].Movements[0]", await Id("power clean")),
        ("Parts[2].Type", "for_time"), ("Parts[2].Description", "Fran"), ("Parts[2].Outcome", "finished"), ("Parts[2].TimeMin", "4"), ("Parts[2].Movements[0]", await Id("thruster")), ("Parts[2].Movements[1]", await Id("pull-up")),
        ("Parts[3].Type", "amrap"), ("Parts[3].DurationMin", "10"), ("Parts[3].Description", "Cindy"), ("Parts[3].Rounds", "12"), ("Parts[3].Movements[0]", await Id("pull-up")), ("Parts[3].Movements[1]", await Id("push-up")),
    ];

    private static async Task<string> Log(HttpClient browser, (string, string)[] fields, string path = "/sessions/new")
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        var response = await browser.Post(path, token, [("Date", "2026-12-03"), .. fields]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }

    private async Task<string> Id(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken)).ToString();
    }

    private async Task<string> AddMovement(string name)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var athlete = await db.Athletes.Select(a => a.Id).FirstAsync(TestContext.Current.CancellationToken);
        var movement = Domain.Movement.AddedBy(athlete, name, isLift: false, DateTimeOffset.UtcNow);
        db.Movements.Add(movement);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return movement.Id.ToString();
    }
}
