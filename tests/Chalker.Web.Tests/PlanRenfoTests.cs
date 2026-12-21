using System.Globalization;
using System.Net;
using System.Text.Json;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #204 and #220: plan a Renfo session for the skills I want to improve, then validate it.
public class PlanRenfoTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Proposal = "/sessions/plan?skill=ring-row&skill=knee-push-up";

    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    private DateOnly Today => DateOnly.FromDateTime(LocalNow);

    private static string Minute(DateTime at) => at.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    [Fact]
    public async Task The_skills_page_offers_to_plan_a_Renfo_then_asks_for_skillsets_and_skills()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var tree = await Page(browser, "/skills");
        Assert.Equal("Prévoir un renfo", tree.QuerySelector("main .title-row a[href='/skills/renfo']")!.TextContent.Trim());

        var home = await Page(browser, "/");
        Assert.Null(home.QuerySelector("[aria-labelledby=h-skills] a[href='/skills/renfo']"));

        var skillsets = await Page(browser, "/skills/renfo");
        // #353: Air squat has no Renfo and the other legs skills are locked, so the legs have nothing to offer yet.
        Assert.Equal(["pulling", "pushing", "inversion", "core", "rope", "cardio"], skillsets.QuerySelectorAll("main input[name=skillset]").Select(i => i.GetAttribute("value")));
        Assert.NotNull((await Page(browser, "/skills/renfo?skillset=pulling&skillset=pushing&skillset=core&step=skills")).QuerySelector("main .alert-error"));

        Assert.Equal(63, skillsets.QuerySelectorAll("main .gauge i").Length);
        Assert.Equal(6, skillsets.QuerySelectorAll("main label.pick svg.lift-picto").Length);

        await browser.Post("/skills/ring-row", await browser.AntiforgeryToken("/skills/ring-row"), ("Position", "5"), ("Date", "2026-06-01"));
        var skills = await Page(browser, "/skills/renfo?skillset=pulling&step=skills");
        var offered = skills.QuerySelectorAll("main input[name=skill]").Select(i => i.GetAttribute("value")).ToList();
        // #297: no locked skill; the achieved ring row is there but hidden until asked for.
        Assert.Equal(["box-pull-up", "ring-row"], offered);
        // #336: apart from the others, in a list named by its heading.
        var achievedList = skills.QuerySelector("main .achieved-group ul[aria-labelledby=achieved-pulling]")!;
        Assert.Equal("Déjà acquis", skills.QuerySelector("main #achieved-pulling")!.TextContent);
        Assert.Equal(["ring-row"], achievedList.QuerySelectorAll("li.is-achieved input").Select(i => i.GetAttribute("value")));
        Assert.False(skills.QuerySelector("main input[name=achieved]")!.HasAttribute("checked"));
        Assert.Equal(2, skills.QuerySelectorAll("main .pick-carousel svg.lift-picto").Length);

        var refused = await Page(browser, "/skills/renfo?skillset=pulling&skillset=pushing&skill=box-pull-up&step=propose");
        Assert.NotNull(refused.QuerySelector("main .alert-error"));

        var chosen = await browser.Get("/skills/renfo?skillset=pulling&skillset=pushing&skill=box-pull-up&skill=knee-push-up&step=propose");
        Assert.Equal("/sessions/plan?skill=box-pull-up&skill=knee-push-up&area=mvp-floor", chosen.Headers.Location!.OriginalString);

        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/sessions/plan?skill=ring-row")).StatusCode);
    }

    // #350: "family" was the name of "skillset" in the address.
    [Fact]
    public async Task An_address_from_when_skillsets_were_families_still_works()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var skills = await Page(browser, "/skills/renfo?family=pulling&step=skills");
        Assert.Equal(["ring-row"], skills.QuerySelectorAll("main input[name=skill]").Select(i => i.GetAttribute("value")));
        Assert.Equal("pulling", skills.QuerySelector("main input[type=hidden][name=skillset]")!.GetAttribute("value"));

        var chosen = await browser.Get("/skills/renfo?family=pulling&skillset=pushing&skill=ring-row&skill=knee-push-up&step=propose");
        Assert.Equal("/sessions/plan?skill=ring-row&skill=knee-push-up&area=mvp-floor", chosen.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/skills/tree/pulling")).StatusCode);
    }

    [Fact]
    public async Task A_skillset_fully_achieved_can_be_chosen_and_a_locked_skill_cannot()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await browser.Post("/skills/air-squat", await browser.AntiforgeryToken("/skills/air-squat"), ("Position", "5"), ("Date", "2026-06-01"));
        await browser.Post("/skills/box-pistol-squat", await browser.AntiforgeryToken("/skills/box-pistol-squat"), ("Position", "3"), ("Date", "2026-06-01"));
        await browser.Post("/skills/assisted-pistol-squat", await browser.AntiforgeryToken("/skills/assisted-pistol-squat"), ("Position", "3"), ("Date", "2026-06-01"));
        await browser.Post("/skills/pistol-squat", await browser.AntiforgeryToken("/skills/pistol-squat"), ("Position", "3"), ("Date", "2026-06-01"));

        Assert.Empty((await Page(browser, "/skills/renfo")).QuerySelectorAll("main input[name=skillset][disabled]"));
        var skills = await Page(browser, "/skills/renfo?skillset=legs&step=skills");
        // #353: Air squat is achieved too, and is not offered.
        Assert.Equal(["assisted-pistol-squat", "pistol-squat", "box-pistol-squat"], skills.QuerySelectorAll("main .achieved-group li.is-achieved input").Select(i => i.GetAttribute("value")));
        Assert.Single(skills.QuerySelectorAll("main .pick-carousel"));
        Assert.Equal("Tous les skills sont acquis.", skills.QuerySelector("main .if-achieved-hidden")!.TextContent);
        var chosen = await browser.Get("/skills/renfo?skillset=legs&achieved=true&skill=pistol-squat&step=propose");
        Assert.Equal("/sessions/plan?skill=pistol-squat&area=mvp-floor", chosen.Headers.Location!.OriginalString);

        var locked = await browser.Get("/sessions/plan?skill=bar-dip");
        Assert.Equal("/skills/renfo", locked.Headers.Location!.OriginalString);
    }

    // #353
    [Fact]
    public async Task Air_squat_is_not_offered_for_a_renfo_and_stays_a_skill_of_the_tree()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        // Not achieved: the picker does not offer it, a choice that holds it is refused, and the plan page sends back.
        Assert.DoesNotContain("legs", (await Page(browser, "/skills/renfo")).QuerySelectorAll("main input[name=skillset]").Select(i => i.GetAttribute("value")));
        Assert.NotNull((await Page(browser, "/skills/renfo?skillset=legs&step=skills")).QuerySelector("main .alert-error"));
        Assert.Equal("/skills/renfo", (await browser.Get("/sessions/plan?skill=air-squat")).Headers.Location!.OriginalString);
        Assert.Equal("Disponible", (await Page(browser, "/skills/air-squat")).QuerySelector("p.state")!.TextContent.Trim());
        Assert.Equal("Verrouillé", (await Page(browser, "/skills/pistol-squat")).QuerySelector("p.state")!.TextContent.Trim());

        // It is marked as achieved like any skill, and unlocks Box pistol squat, then Assisted pistol squat, then Pistol squat.
        await browser.Post("/skills/air-squat", await browser.AntiforgeryToken("/skills/air-squat"), ("Position", "5"), ("Date", "2026-06-01"));
        Assert.StartsWith("Acquis", (await Page(browser, "/skills/air-squat")).QuerySelector("p.state")!.TextContent.Trim(), StringComparison.Ordinal);
        Assert.Equal("Disponible", (await Page(browser, "/skills/box-pistol-squat")).QuerySelector("p.state")!.TextContent.Trim());
        await browser.Post("/skills/box-pistol-squat", await browser.AntiforgeryToken("/skills/box-pistol-squat"), ("Position", "3"), ("Date", "2026-06-01"));
        await browser.Post("/skills/assisted-pistol-squat", await browser.AntiforgeryToken("/skills/assisted-pistol-squat"), ("Position", "3"), ("Date", "2026-06-01"));
        Assert.Equal("Disponible", (await Page(browser, "/skills/pistol-squat")).QuerySelector("p.state")!.TextContent.Trim());

        // Its skillset is offered, without Air squat, also with the achieved skills shown.
        Assert.Contains("legs", (await Page(browser, "/skills/renfo")).QuerySelectorAll("main input[name=skillset]").Select(i => i.GetAttribute("value")));
        var skills = await Page(browser, "/skills/renfo?skillset=legs&achieved=true&step=skills");
        Assert.Equal(["pistol-squat", "assisted-pistol-squat", "box-pistol-squat"], skills.QuerySelectorAll("main input[name=skill]").Select(i => i.GetAttribute("value")));
        Assert.NotNull((await Page(browser, "/skills/renfo?skillset=legs&achieved=true&skill=air-squat&step=propose")).QuerySelector("main .alert-error"));
        Assert.NotNull((await Page(browser, "/skills/renfo?skillset=legs&achieved=true&skill=air-squat&skill=pistol-squat&step=propose")).QuerySelector("main .alert-error"));
        Assert.Equal("/skills/renfo", (await browser.Get("/sessions/plan?skill=air-squat&skill=pistol-squat")).Headers.Location!.OriginalString);
        var chosen = await browser.Get("/skills/renfo?skillset=legs&skill=pistol-squat&step=propose");
        Assert.Equal("/sessions/plan?skill=pistol-squat&area=mvp-floor", chosen.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/sessions/plan?skill=pistol-squat")).StatusCode);

        // A skill other than Air squat keeps its Renfo.
        Assert.Contains("knee-push-up", (await Page(browser, "/skills/renfo?skillset=pushing&step=skills")).QuerySelectorAll("main input[name=skill]").Select(i => i.GetAttribute("value")));
        Assert.Equal(HttpStatusCode.OK, (await browser.Get("/sessions/plan?skill=knee-push-up")).StatusCode);
    }

    // #340
    [Fact]
    public void Every_implement_has_a_pictogram_and_the_sprite_is_that_of_the_design_system()
    {
        Assert.All(MovementCatalogue.ImplementNames, i => Assert.NotNull(Chalker.Web.EquipmentPictograms.EquipmentPictogram.Of(i)));

        var root = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(root, "docs", "ui-design")))
        {
            root = Path.GetDirectoryName(root)!;
        }

        Assert.Equal(
            File.ReadAllText(Path.Combine(root, "docs", "ui-design", "design-system", "assets", "equipment-pictograms.svg")),
            File.ReadAllText(Path.Combine(root, "src", "Chalker.Web", "EquipmentPictograms", "equipment-pictograms.svg")));
    }

    [Fact]
    public async Task The_proposal_is_a_warm_up_then_Renfo_parts_that_I_can_change()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, Proposal);

        Assert.Equal("Étape 3 sur 3 · suggestion", page.QuerySelector("main .eyebrow")!.TextContent);
        Assert.Contains("dont 10 min d'échauffement", page.QuerySelector("main .plan-summary")!.TextContent, StringComparison.Ordinal);
        var types = page.PartTypes().ToList();
        Assert.InRange(types.Count, 3, 7);
        Assert.All(types, type => Assert.Equal("accessory", type));
        Assert.Equal("Parts[0].Warmup", Assert.Single(page.QuerySelectorAll("input[name$='.Warmup'][checked]")).GetAttribute("name"));
        Assert.Equal("4", page.QuerySelector("input#p2-times")!.GetAttribute("value"));
        Assert.Contains("12 à 15 reps", page.QuerySelector("textarea#p2-desc")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("12", page.QuerySelector("input#p2-mv1-reps")!.GetAttribute("value"));
        Assert.Contains(page.QuerySelectorAll("#partie-2 input[data-rest]"), i => i.GetAttribute("value") == "1:30");
        var date = page.QuerySelector("input#date")!;
        Assert.Equal((Minute(LocalNow), Iso(Today) + "T00:00", null), (date.GetAttribute("value"), date.GetAttribute("min"), date.GetAttribute("max")));
        Assert.Empty(page.QuerySelectorAll("input[name$='.Rounds'], input[name$='.Outcome'], input[name$='.Result']"));
        // ADR 0049: a plan offers every type, without a score.
        Assert.Equal(["amrap", "for_time", "emom", "strength", "accessory", "free_form"], page.QuerySelectorAll("#partie-1 .seg-types input").Select(i => i.GetAttribute("value")));
        Assert.Equal("Planifier", page.QuerySelector(".actionbar button")!.TextContent.Trim());
        Assert.Equal(0, await Sessions());
    }

    // #298
    [Fact]
    public async Task The_saved_plan_keeps_its_skills_which_colour_its_run()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var row = await MovementId("db row");

        var saved = await browser.Post("/sessions/plan?skill=ring-row", await browser.AntiforgeryToken("/sessions/plan?skill=ring-row"),
            ("Date", Minute(LocalNow.AddMinutes(1))), ("Parts[0].Type", "accessory"), ("Parts[0].Movements[0]", row), ("Parts[0].Reps[0]", "12"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var run = await Page(browser, $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run");

        Assert.Equal("pulling", run.QuerySelector("#run-plan [data-step]")!.GetAttribute("data-skillset"));
    }

    [Fact]
    public async Task A_lift_with_a_record_starts_at_about_65_percent_of_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var bench = await MovementId("bench press");
        await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", bench), ("Reps", "1"), ("Load", "100"), ("Date", Iso(Today)), ("Note", ""));
        // An achieved skill is proposed in base (ADR 0035).
        await browser.Post("/skills/knee-push-up", await browser.AntiforgeryToken("/skills/knee-push-up"), ("Position", "4"), ("Date", "2026-06-01"));

        var page = await Page(browser, "/sessions/plan?skill=knee-push-up");

        Assert.Contains(page.QuerySelectorAll("input[name$='.Value']"), i => i.GetAttribute("value") == "65");
        Assert.Equal("4", page.QuerySelector("input#p2-times")!.GetAttribute("value"));
        Assert.StartsWith("Base · 12 à 15 reps", page.QuerySelector("textarea#p2-desc")!.TextContent.Trim(), StringComparison.Ordinal);
    }

    // #355, ADR 0035: until the athlete can change the type (#356), the page takes the proposed one.
    [Fact]
    public async Task A_skill_not_yet_done_is_proposed_in_strength_once_a_1RM_gives_a_load()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        const string path = "/sessions/plan?skill=ring-row";
        var without = await Page(browser, path);
        var bench = await MovementId("bench press");
        await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", bench), ("Reps", "1"), ("Load", "100"), ("Date", Iso(Today)), ("Note", ""));

        var page = await Page(browser, path);

        // Without a 1RM: base, DB Row and Bicep curl in a superset.
        Assert.Equal("4", without.QuerySelector("input#p2-times")!.GetAttribute("value"));
        Assert.StartsWith("Superset A · Base · 12 à 15 reps", without.QuerySelector("textarea#p2-desc")!.TextContent.Trim(), StringComparison.Ordinal);
        Assert.Equal(await MovementId("db row"), without.QuerySelector("input[name='Parts[1].Movements[0]']")!.GetAttribute("value"));

        // With one: Pendlay row, the first row that can take strength, 5 times 5 reps at 85 % of 0.85 of 100 kg with
        // 2 min 30 of rest; then Bicep curl, an isolation movement, in base.
        Assert.Equal(await MovementId("pendlay row"), page.QuerySelector("input[name='Parts[1].Movements[0]']")!.GetAttribute("value"));
        Assert.Equal("5", page.QuerySelector("input#p2-times")!.GetAttribute("value"));
        Assert.Equal("5", page.QuerySelector("input#p2-mv1-reps")!.GetAttribute("value"));
        Assert.Equal("70", page.QuerySelector("input[name='Parts[1].Qty[0].Value']")!.GetAttribute("value"));
        Assert.Equal("2:30", page.QuerySelector("#partie-2 input[data-rest]")!.GetAttribute("value"));
        Assert.StartsWith("Force · 3 à 6 reps", page.QuerySelector("textarea#p2-desc")!.TextContent.Trim(), StringComparison.Ordinal);
        Assert.Equal(await MovementId("bicep curl"), page.QuerySelector("input[name='Parts[2].Movements[0]']")!.GetAttribute("value"));
        Assert.Equal("4", page.QuerySelector("input#p3-times")!.GetAttribute("value"));
        Assert.StartsWith("Base · 12 à 15 reps", page.QuerySelector("textarea#p3-desc")!.TextContent.Trim(), StringComparison.Ordinal);
        // The type asked in the address wins over the proposed one (#356).
        Assert.Equal("4", (await Page(browser, path + "&type[ring-row]=base")).QuerySelector("input#p2-times")!.GetAttribute("value"));

        // The die on a part alone: a row too light for strength brings the sets, the rest and the target of base.
        // It proposes five rows, none of them twice, and three are not bells: the fourth draw gives one at the latest.
        var drawn = page;
        string[] bells = [await MovementId("db row"), await MovementId("kb row")];
        for (var i = 0; i < 4 && !bells.Contains(drawn.QuerySelector("input[name='Parts[1].Movements[0]']")!.GetAttribute("value")); i++)
        {
            drawn = await Act(browser, path, drawn, "mv-random-2-1");
            Assert.Equal(drawn.QuerySelector("input[name='Parts[1].Movements[0]']")!.GetAttribute("value") == await MovementId("barbell row") ? "5" : "4",
                drawn.QuerySelector("input#p2-times")!.GetAttribute("value"));
        }

        Assert.Equal("12", drawn.QuerySelector("input#p2-mv1-reps")!.GetAttribute("value"));
        Assert.Equal("1:30", drawn.QuerySelector("#partie-2 input[data-rest]")!.GetAttribute("value"));
        Assert.StartsWith("Base · 12 à 15 reps", drawn.QuerySelector("textarea#p2-desc")!.TextContent.Trim(), StringComparison.Ordinal);
    }

    // #354, ADR 0035: Double-under lists Hang power clean, Standing calf raise and Push jerk.
    [Fact]
    public async Task A_power_movement_is_proposed_in_short_sets_and_a_movement_picked_in_its_place_brings_its_own()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await browser.Post("/skills/single-under", await browser.AntiforgeryToken("/skills/single-under"), ("Position", "5"), ("Date", "2026-06-01"));
        var clean = await MovementId("hang power clean");
        var bench = await MovementId("bench press");
        await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", clean), ("Reps", "1"), ("Load", "100"), ("Date", Iso(Today)), ("Note", ""));
        const string path = "/sessions/plan?skill=double-under";

        var page = await Page(browser, path);

        // The two power movements first, each alone: 5 sets of 3 reps at 65 % with 2 min of rest.
        Assert.Equal(
            [clean, await MovementId("push jerk"), await MovementId("standing calf raise")],
            Enumerable.Range(1, 3).Select(i => page.QuerySelector($"input[name='Parts[{i}].Movements[0]']")!.GetAttribute("value")));
        Assert.Equal(("5", "3", "65", "2:00"), Shown(page, 2));
        Assert.StartsWith("Puissance · 3 reps rapides", page.QuerySelector("textarea#p2-desc")!.TextContent.Trim(), StringComparison.Ordinal);
        Assert.DoesNotContain("12 à 15", page.QuerySelector("textarea#p2-desc")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("5", page.QuerySelector("input#p3-times")!.GetAttribute("value"));
        Assert.Equal("4", page.QuerySelector("input#p4-times")!.GetAttribute("value"));
        Assert.Contains("12 à 15 reps", page.QuerySelector("textarea#p4-desc")!.TextContent, StringComparison.Ordinal);

        // A base movement picked in place of a power one alone in its part: the part takes its sets, rest and target.
        var picked = await Act(browser, path, await Act(browser, path, page, "mv-edit-2-1"), $"mv-swap-2-{bench}");
        Assert.Equal(("4", "12", null, "1:30"), Shown(picked, 2) with { Load = null });
        Assert.Contains("12 à 15 reps", picked.QuerySelector("textarea#p2-desc")!.TextContent, StringComparison.Ordinal);

        var back = await Act(browser, path, await Act(browser, path, picked, "mv-edit-2-1"), $"mv-swap-2-{clean}");
        Assert.Equal(("5", "3", "65", "2:00"), Shown(back, 2));
        Assert.Contains("3 reps rapides", back.QuerySelector("textarea#p2-desc")!.TextContent, StringComparison.Ordinal);

        static (string? Times, string? Reps, string? Load, string? Pause) Shown(IHtmlDocument document, int part) => (
            document.QuerySelector($"input#p{part}-times")!.GetAttribute("value"),
            document.QuerySelector($"input#p{part}-mv1-reps")!.GetAttribute("value"),
            document.QuerySelector($"input[name='Parts[{part - 1}].Qty[0].Value']")!.GetAttribute("value"),
            document.QuerySelector($"#partie-{part} input[data-rest]")!.GetAttribute("value"));
    }

    [Fact]
    public async Task A_barbell_movement_that_is_not_a_lift_starts_from_its_reference_lift()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var press = await MovementId("strict press");
        await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", press), ("Reps", "1"), ("Load", "100"), ("Date", Iso(Today)), ("Note", ""));
        var shrug = await MovementId("overhead shrug");

        // Half wall walk: Barbell row is no longer proposed for Ring row, which keeps DB Row of the family (#351).
        var page = await Page(browser, "/sessions/plan?skill=half-wall-walk");

        var line = page.QuerySelectorAll("input[name$='.Movements[0]'], input[name$='.Movements[1]']").Single(i => i.GetAttribute("value") == shrug);
        var name = line.GetAttribute("name")!;
        var part = name[..name.IndexOf(".Movements", StringComparison.Ordinal)];
        var index = name[^2];
        var load = page.QuerySelectorAll($"input[name^='{part}.Qty'][name$='.Line']").Single(i => i.GetAttribute("value") == index.ToString())
            .GetAttribute("name")!.Replace(".Line", ".Value", StringComparison.Ordinal);
        // 0.90 of 100 kg, then 65 %: 58.5, to the nearest 5 kg.
        Assert.Equal("60", page.QuerySelector($"input[name='{load}']")!.GetAttribute("value"));
    }

    [Fact]
    public async Task A_carry_is_proposed_with_its_load_its_time_told_by_the_part_and_timed_in_the_run()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var deadlift = await MovementId("deadlift");
        await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", deadlift), ("Reps", "1"), ("Load", "100"), ("Date", Iso(Today)), ("Note", ""));
        var carry = await MovementId("farmer carry");
        const string path = "/sessions/plan?skill=box-knee-raise";

        var page = await Page(browser, path);

        var line = page.QuerySelectorAll("input[name*='.Movements[']").Single(i => i.GetAttribute("value") == carry);
        var name = line.GetAttribute("name")!;
        var part = name[..name.IndexOf(".Movements", StringComparison.Ordinal)];
        var load = page.QuerySelectorAll($"input[name^='{part}.Qty'][name$='.Line']").Single(i => i.GetAttribute("value") == name[^2].ToString())
            .GetAttribute("name")!.Replace(".Line", "", StringComparison.Ordinal);
        // 45 % of 100 kg, then 65 %: the 32 kg kettlebell, one in each hand.
        Assert.Equal("32", page.QuerySelector($"input[type=radio][name='{load}.Value'][checked]")!.GetAttribute("value"));
        Assert.True(page.QuerySelector($"input[name='{load}.Pair']")!.HasAttribute("checked"));
        Assert.Contains("30", page.QuerySelector($"[name='{part}.Description']")!.TextContent, StringComparison.Ordinal);

        var saved = await Submit(browser, path, page);
        var run = await Page(browser, $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run");

        var step = run.QuerySelectorAll("#run-plan [data-step]").First(s => s.TextContent.Contains("Farmer carry", StringComparison.Ordinal));
        Assert.Equal(("30", "32", "true"), (step.GetAttribute("data-seconds"), step.GetAttribute("data-load"), step.GetAttribute("data-pair")));
    }

    // #323
    [Fact]
    public async Task A_movement_done_from_a_plan_is_proposed_from_what_was_lifted()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var bench = await MovementId("bench press");
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", Iso(Today.AddDays(1)) + "T10:00"), ("Parts[0].Type", "accessory"),
            ("Parts[0].Movements[0]", bench), ("Parts[0].Reps[0]", "12"), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "40"));
        var session = Html.SessionId(saved.Headers.Location!.OriginalString);
        _app.Time.Advance(TimeSpan.FromDays(2));
        browser = await _app.SignedInBrowser(StubUser.Member());
        var edit = $"/sessions/{session}/edit?form=full";
        await Submit(browser, edit, await Page(browser, edit));

        var page = await Page(browser, "/sessions/plan?skill=knee-push-up");

        Assert.Contains(page.QuerySelectorAll("input[name$='.Value']"), i => i.GetAttribute("value") == "40");
    }

    // #357
    [Fact]
    public async Task A_heavy_load_follows_the_reps_of_its_own_target_and_another_prescription_starts_from_the_1RM()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var bench = await MovementId("bench press");
        await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", bench), ("Reps", "1"), ("Load", "100"), ("Date", Iso(Today)), ("Note", ""));
        browser = await Done(browser, bench, reps: "6", load: "50");

        // Knee push-up is achieved, so push-up can be chosen.
        await browser.Post("/skills/knee-push-up", await browser.AntiforgeryToken("/skills/knee-push-up"), ("Position", "4"), ("Date", "2026-06-01"));

        // Push-up, not yet done, is in strength: 6 reps were the top of 3 to 6, so 5 kg more than the 50 kg lifted.
        var strength = await Page(browser, "/sessions/plan?skill=push-up");
        Assert.Equal("5", strength.QuerySelector("input#p2-times")!.GetAttribute("value"));
        Assert.Equal("55", strength.QuerySelector("input[name='Parts[1].Qty[0].Value']")!.GetAttribute("value"));

        // Achieved, it is in base: the load of the heavy sets says nothing of 12 reps, so 65 % of the 1RM.
        await browser.Post("/skills/push-up", await browser.AntiforgeryToken("/skills/push-up"), ("Position", "4"), ("Date", "2026-06-01"));
        var inBase = await Page(browser, "/sessions/plan?skill=push-up");
        Assert.Equal("4", inBase.QuerySelector("input#p2-times")!.GetAttribute("value"));
        Assert.Equal("65", inBase.QuerySelector("input[name='Parts[1].Qty[0].Value']")!.GetAttribute("value"));
    }

    // #357, decided with the owner: the load of a power movement is 65 % of its 1RM and does not climb with the reps.
    [Fact]
    public async Task A_power_movement_stays_at_its_share_of_the_1RM_and_without_one_at_what_was_lifted()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await browser.Post("/skills/single-under", await browser.AntiforgeryToken("/skills/single-under"), ("Position", "5"), ("Date", "2026-06-01"));
        var clean = await MovementId("hang power clean");
        // 4 reps: a Renfo set of 1, 3 or 5 reps would now be a record (#873), and the load would come from it.
        browser = await Done(browser, clean, reps: "4", load: "40");

        var lifted = await Page(browser, "/sessions/plan?skill=double-under");
        Assert.Equal(clean, lifted.QuerySelector("input[name='Parts[1].Movements[0]']")!.GetAttribute("value"));
        Assert.Equal("40", lifted.QuerySelector("input[name='Parts[1].Qty[0].Value']")!.GetAttribute("value"));

        await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", clean), ("Reps", "1"), ("Load", "100"), ("Date", Iso(Today)), ("Note", ""));
        var fromMax = await Page(browser, "/sessions/plan?skill=double-under");
        Assert.Equal("65", fromMax.QuerySelector("input[name='Parts[1].Qty[0].Value']")!.GetAttribute("value"));
    }

    // #356
    [Fact]
    public async Task The_type_of_a_skill_is_shown_can_be_changed_and_travels_in_the_address()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        // Without a 1RM: base, and strength cannot be chosen; a sentence names the PR to record.
        var without = await Page(browser, "/sessions/plan/types?skill=knee-push-up");
        Assert.True(without.QuerySelector("input[value=strength]")!.HasAttribute("disabled"));
        Assert.Contains("enregistre un PR de Bench press", without.QuerySelector("fieldset .hint")!.TextContent, StringComparison.Ordinal);

        await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", await MovementId("bench press")), ("Reps", "1"), ("Load", "100"), ("Date", Iso(Today)), ("Note", ""));
        var proposed = await Page(browser, "/sessions/plan?skill=knee-push-up");
        Assert.Contains("Force 5 × 5 · proposé", Text(proposed.QuerySelector(".renfo-type")!), StringComparison.Ordinal);
        Assert.Equal("/sessions/plan/types?skill=knee-push-up&form=full", proposed.QuerySelector("a.text-link[href^='/sessions/plan/types']")!.GetAttribute("href"));

        var types = await Page(browser, "/sessions/plan/types?skill=knee-push-up");
        Assert.True(types.QuerySelector("input[name='type[knee-push-up]'][value=strength]")!.HasAttribute("checked"));
        Assert.Equal("/sessions/plan", types.QuerySelector("form[method=get]")!.GetAttribute("action"));

        var changed = await Page(browser, "/sessions/plan?skill=knee-push-up&type%5Bknee-push-up%5D=base");
        Assert.Contains("Base 4 × 12", Text(changed.QuerySelector(".renfo-type")!), StringComparison.Ordinal);
        Assert.DoesNotContain("proposé", Text(changed.QuerySelector(".renfo-type")!), StringComparison.Ordinal);
        Assert.Equal("4", changed.QuerySelector("input#p2-times")!.GetAttribute("value"));

        // An unknown type gives the proposed one.
        var unknown = await Page(browser, "/sessions/plan?skill=knee-push-up&type%5Bknee-push-up%5D=power");
        Assert.Equal("5", unknown.QuerySelector("input#p2-times")!.GetAttribute("value"));
    }

    // #361: a skill started is practised first, then loaded; a skill of the cardio skillset has no such type.
    [Fact]
    public async Task A_skill_started_is_proposed_in_transfer_with_its_practice_first_and_the_cardio_has_no_transfer()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await browser.Post("/skills/knee-push-up", await browser.AntiforgeryToken("/skills/knee-push-up"), ("Position", "4"), ("Date", "2026-06-01"));
        await browser.Post("/skills/push-up", await browser.AntiforgeryToken("/skills/push-up"), ("Position", "2"), ("Date", "2026-06-01"));

        var proposed = await Page(browser, "/sessions/plan?skill=push-up");
        Assert.Contains("Transfert · proposé", Text(proposed.QuerySelector(".renfo-type")!), StringComparison.Ordinal);
        // After the warm-up: the skill itself, half of its 2 reps, with the rest of its kind.
        Assert.Equal("5", proposed.QuerySelector("input#p2-times")!.GetAttribute("value"));
        Assert.Equal("1", proposed.QuerySelector("input#p2-mv1-reps")!.GetAttribute("value"));
        Assert.Contains("Transfert", proposed.QuerySelector("textarea[name='Parts[1].Description']")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("la moitié de ton meilleur enchaînement", proposed.QuerySelector("textarea[name='Parts[1].Description']")!.TextContent, StringComparison.Ordinal);

        var types = await Page(browser, "/sessions/plan/types?skill=push-up");
        Assert.Equal(3, types.QuerySelectorAll("input[name='type[push-up]']").Length);
        Assert.True(types.QuerySelector("input[name='type[push-up]'][value=transfer]")!.HasAttribute("checked"));
        Assert.NotNull(types.QuerySelector("input[value=transfer] ~ svg .lp-fig"));

        var cardio = await Page(browser, "/sessions/plan/types?skill=burpee");
        Assert.Equal(2, cardio.QuerySelectorAll("input[name='type[burpee]']").Length);
        Assert.Null(cardio.QuerySelector("input[value=transfer]"));
    }

    // #822, ADR 0056.
    [Fact]
    public async Task The_proposal_opens_on_the_summary_and_saves_the_plan_the_long_form_would()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        const string path = Proposal + "&area=mvp-floor";
        var page = await Steps(browser, path);
        var form = page.QuerySelector("#steps-form")!;
        var given = Given(page);

        Assert.Null(page.QuerySelector("#session-form"));
        Assert.Equal(("yes", "yes"), (form.GetAttribute("data-proposing"), form.GetAttribute("data-outbox-never")));
        Assert.Equal(("Renfo Skill", "Renfo Skill · suggestion", "edit"), (given.GetProperty("title").GetString(), given.GetProperty("eyebrow").GetString(), given.GetProperty("opens").GetString()));
        Assert.Equal(path + "&form=full", page.QuerySelector("noscript a.btn-primary")!.GetAttribute("href"));
        Assert.Equal("/skills/renfo", page.QuerySelector("[data-step=edit] .back-title a")!.GetAttribute("href"));
        Assert.StartsWith("≈ ", page.QuerySelector("[data-step=edit] > p strong")!.TextContent, StringComparison.Ordinal);
        // The place and the type of work, under the date, ask before they leave.
        Assert.Equal(["/skills/renfo", "/sessions/plan/types?skill=ring-row&skill=knee-push-up&area=mvp-floor"], page.QuerySelectorAll("[data-step=edit] a.row[data-leave]").Select(a => a.GetAttribute("href")));
        Assert.Equal(["Lieu", "Type de travail"], page.QuerySelectorAll("[data-step=edit] a.row[data-leave] .row-title").Select(t => t.TextContent));
        Assert.True(given.GetProperty("parts")[0].GetProperty("warm").GetBoolean());

        var refused = await (await browser.Post(path, TokenOf(page), [("Date", Minute(LocalNow.AddDays(-1))), ("Steps", "{\"parts\":[]}"), .. FieldsOf(given)])).ReadHtml();
        Assert.Equal("date", Assert.Single(refused.QuerySelectorAll("[data-refused] li")).GetAttribute("data-field"));
        // What was changed is told from the proposal, still there.
        Assert.Equal(given.GetRawText(), Given(refused).GetRawText());
        Assert.Equal(0, await Sessions());

        var steps = await Saved(browser, await browser.Post(path, TokenOf(page), [("Date", Minute(LocalNow.AddDays(1))), ("Steps", "{\"parts\":[]}"), .. FieldsOf(given)]));
        Assert.StartsWith("Renfo ", steps, StringComparison.Ordinal);
        Assert.Equal(await Saved(browser, await SubmitAsShown(browser, path)), steps);
    }

    [Fact]
    public async Task A_movement_of_the_proposal_is_drawn_or_chosen_with_its_reps_and_load()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var page = await Steps(browser, Proposal);
        var (given, token) = (Given(page), TokenOf(page));
        var parts = given.GetProperty("parts").EnumerateArray().ToList();
        var p = parts.FindIndex(part => !part.GetProperty("warm").GetBoolean());
        static List<JsonElement> Lines(JsonElement part) => [.. part.GetProperty("blocks").EnumerateArray().SelectMany(b => b.GetProperty("lines").EnumerateArray())];
        static string Name(JsonElement line) => line.GetProperty("name").GetString()!;
        async Task<HttpResponseMessage> Ask(string about, params (string, string)[] more) => await browser.Post($"{Proposal}&handler=Move&{about}", token, [.. FieldsOf(given), .. more]);

        // The steps count in rounds what the proposal counts in times.
        var before = Lines(parts[p]);
        var inSession = parts.SelectMany(Lines).Select(Name).ToHashSet();
        var answer = JsonElement.Parse(await (await Ask($"part={p}&line=0")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var drawn = Lines(answer.GetProperty("part"));
        Assert.Equal(before.Count, drawn.Count);
        Assert.DoesNotContain(Name(drawn[0]), inSession);
        Assert.Equal(before.Skip(1).Select(Name), drawn.Skip(1).Select(Name));
        Assert.Equal([Name(before[0])], answer.GetProperty("drawn").EnumerateArray().Select(n => n.GetString()));

        // Chosen, a row of the catalogue; named by the athlete, a movement the catalogue lacked.
        var row = JsonElement.Parse(await (await Ask($"part={p}&line=0&movement={await MovementId("pendlay row")}")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("Pendlay row", Name(Lines(row.GetProperty("part"))[0]));
        Assert.Equal("12", Lines(row.GetProperty("part"))[0].GetProperty("n").GetString());
        var named = JsonElement.Parse(await (await Ask($"part={p}&line=0&movement=new:Planche sur sable")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("Planche sur sable", Name(Lines(named.GetProperty("part"))[0]));

        // The warm-up, a rest, a line or a movement that is not there.
        var rest = before.FindIndex(line => line.GetProperty("rests").ValueKind == JsonValueKind.Array);
        foreach (var about in new[] { "part=0&line=0", $"part={p}&line={rest}", $"part={p}&line=99", "part=99&line=0", $"part={p}&line=0&movement={Guid.NewGuid()}" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Ask(about)).StatusCode);
        }

        Assert.Equal(0, await Sessions());
    }

    [Fact]
    public async Task Nothing_possible_at_the_place_is_said_with_no_part_to_plan()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var page = await Steps(browser, "/sessions/plan?skill=rope-foot-lock&area=home");

        Assert.NotNull(page.QuerySelector("main .alert-error"));
        Assert.Null(page.QuerySelector("#steps-form, #session-form"));
        Assert.Equal("/skills/renfo", page.QuerySelector("main .actionbar a.btn-primary")!.GetAttribute("href"));
    }

    private static string Text(AngleSharp.Dom.IElement element) =>
        string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Plans a Renfo part of one set of a movement for tomorrow, then validates it as written two days later.</summary>
    private async Task<HttpClient> Done(HttpClient browser, string movement, string reps, string load)
    {
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", Iso(Today.AddDays(1)) + "T10:00"), ("Parts[0].Type", "accessory"),
            ("Parts[0].Movements[0]", movement), ("Parts[0].Reps[0]", reps), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", load));
        _app.Time.Advance(TimeSpan.FromDays(2));
        browser = await _app.SignedInBrowser(StubUser.Member());
        var edit = $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/edit?form=full";
        await Submit(browser, edit, await Page(browser, edit));
        return browser;
    }

    [Fact]
    public async Task A_movement_of_the_proposal_changes_at_random_or_by_choice_with_the_load_proposed_for_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var bench = await MovementId("bench press");
        await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", bench), ("Reps", "1"), ("Load", "100"), ("Date", Iso(Today)), ("Note", ""));
        // Push-up, whose movements are the variants of Bench press, available once the knee push-up is achieved.
        await browser.Post("/skills/knee-push-up", await browser.AntiforgeryToken("/skills/knee-push-up"), ("Position", "4"), ("Date", "2026-06-01"));

        const string path = "/sessions/plan?skill=push-up";
        var page = await Page(browser, path);
        Assert.Empty(page.QuerySelectorAll("#partie-1 .mv-change"));
        Assert.NotNull(page.QuerySelector("#partie-2 .has-die > #p2-mv1-random"));
        var first = Line(page);

        var drawn = await Act(browser, path, page, "mv-random-2-1");
        // #351: the die first offers the other variants of the family of Bench press, all of them: it draws among them at random.
        var catalogue = MovementSeed.LoadCatalogue();
        var family = catalogue.Find(Movement.KeyOf("bench press"))!.VariantOf;
        var variants = new List<string>();
        foreach (var variant in catalogue.All.Where(m => m.VariantOf == family && Movement.KeyOf(m.Name) != "bench press"))
        {
            variants.Add(await MovementId(Movement.KeyOf(variant.Name)));
        }

        Assert.Contains(Line(drawn), variants);
        Assert.NotNull(drawn.QuerySelector("input[name='Parts[1].Drawn']"));
        Assert.Equal("p2-mv1-random", Assert.Single(drawn.QuerySelectorAll(".die-rolled")).Id);

        var picked = await Act(browser, path, await Act(browser, path, drawn, "mv-edit-2-1"), $"mv-swap-2-{bench}");
        Assert.Equal(bench, Line(picked));
        // Push-up, not yet done, is proposed in strength with a 1RM: 85 % of it, 5 reps (ADR 0035).
        Assert.Equal("85", picked.QuerySelector("input[name='Parts[1].Qty[0].Value']")!.GetAttribute("value"));
        Assert.Equal("5", picked.QuerySelector("input#p2-mv1-reps")!.GetAttribute("value"));
        Assert.Equal("5", picked.QuerySelector("input#p2-times")!.GetAttribute("value"));
        Assert.False(picked.QuerySelector("#p2-mv1-random")!.HasAttribute("disabled"));

        // A movement just added has no muscles, and the fresh proposal of this skill already holds all its movements.
        const string whole = "/sessions/plan?skill=box-knee-raise";
        var picker = await (await Submit(browser, whole, await Page(browser, whole), ("Parts[1].Picking", "true"), ("Action", "show"))).ReadHtml();
        ((IHtmlInputElement)picker.QuerySelector("input[name='Parts[1].NewName']")!).Value = "Towel push";
        var added = await Act(browser, whole, picker, "mv-new-2");
        Assert.True(added.QuerySelectorAll("#partie-2 button.die")[^1].HasAttribute("disabled"));
        Assert.Equal(0, await Sessions());

        static string Line(IHtmlDocument document) => document.QuerySelector("input[name='Parts[1].Movements[0]']")!.GetAttribute("value")!;
    }

    // #313
    [Fact]
    public async Task The_choice_asks_for_the_place_and_leads_to_the_proposal_for_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var step = await Page(browser, "/skills/renfo?skillset=pushing&step=skills");
        Assert.Equal(["home", "mvp-floor", "mvp-mezzanine"], step.QuerySelectorAll("main input[name=area]").Select(i => i.GetAttribute("value")));
        Assert.Equal(["Chez moi", "CrossFit MVP · Floor", "CrossFit MVP · Mezzanine"], step.QuerySelectorAll("main label[for^=area-]").Select(l => l.TextContent));
        Assert.Equal(["mvp-floor"], step.QuerySelectorAll("main input[name=area]").Where(i => i.HasAttribute("checked")).Select(i => i.GetAttribute("value")));

        var chosen = await browser.Get("/skills/renfo?skillset=pushing&skill=knee-push-up&area=home&step=propose");
        Assert.Equal("/sessions/plan?skill=knee-push-up&area=home", chosen.Headers.Location!.OriginalString);
        Assert.NotNull((await Page(browser, "/skills/renfo?skillset=pushing&skill=knee-push-up&area=garage&step=propose")).QuerySelector("main .alert-error"));
    }

    // #313
    [Fact]
    public async Task A_Renfo_proposed_for_home_holds_what_can_be_done_there_and_keeps_its_area()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        const string home = "/sessions/plan?skill=knee-push-up&area=home";

        var page = await Page(browser, home);
        Assert.Equal("Lieu : Chez moi", page.QuerySelector("main .plan-area strong")!.TextContent);
        Assert.Null(page.QuerySelector("main .alert-error"));
        Assert.NotNull(page.QuerySelector("form#session-form"));

        var saved = await SubmitAsShown(browser, home);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        Assert.Equal("home", await db.Database.SqlQueryRaw<string>("SELECT area_key AS \"Value\" FROM sessions").SingleAsync(TestContext.Current.CancellationToken));
        Assert.Equal("Lieu : Chez moi", (await Page(browser, saved.Headers.Location!.OriginalString)).QuerySelector("main .stack-sm .muted")!.TextContent);
    }

    // #313
    [Fact]
    public async Task The_page_says_when_nothing_can_be_done_in_the_area()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, "/sessions/plan?skill=rope-foot-lock&area=home");

        Assert.NotNull(page.QuerySelector("main .alert-error"));
        Assert.Null(page.QuerySelector("form#session-form"));
    }

    // #313
    [Fact]
    public async Task An_address_without_an_area_is_proposed_as_before_and_leaves_no_area()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        Assert.Null((await Page(browser, Proposal)).QuerySelector("main .plan-area"));
        Assert.Equal(HttpStatusCode.Redirect, (await SubmitAsShown(browser, Proposal)).StatusCode);
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        Assert.Null(await db.Database.SqlQueryRaw<string?>("SELECT area_key AS \"Value\" FROM sessions").SingleAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_plan_of_today_counts_nowhere_until_I_validate_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await SubmitAsShown(browser, Proposal);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var card = saved.Headers.Location!.OriginalString;
        var plan = await Page(browser, card);
        Assert.Equal("Planifiée", plan.QuerySelector("main .stack-sm .tag")!.TextContent);
        Assert.Null(plan.QuerySelector("main .lift-anatomy"));
        Assert.Null(plan.QuerySelector("main .score-hero"));
        // The band holds the chip that runs the plan; "Valider" comes first among the actions (#558).
        Assert.Equal($"/sessions/{Html.SessionId(card)}/run", plan.QuerySelector("main .score-band a.run-chip")!.GetAttribute("href"));
        Assert.Equal(["Valider", "Refaire un autre jour"], plan.QuerySelectorAll("main .btn-row a.btn:not(.btn-danger)").Select(a => a.TextContent.Trim()));

        var form = await Page(browser, Html.EditPath(card));
        Assert.Equal("Valider la séance", form.QuerySelector("main h1")!.TextContent);
        // #257: a time to come moves the plan, so the field takes one.
        Assert.Null(form.QuerySelector("input#date")!.GetAttribute("max"));

        Assert.Equal(HttpStatusCode.Redirect, (await SubmitAsShown(browser, Html.EditPath(card))).StatusCode);

        var done = await Page(browser, card);
        Assert.Null(done.QuerySelector("main .stack-sm .tag"));
        Assert.Null(done.QuerySelector("main .run-chip"));
        Assert.NotNull(done.QuerySelector("main .lift-anatomy"));
        Assert.StartsWith("Modifier", done.QuerySelector("main .session-head a.btn")!.TextContent.Trim(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Before_its_day_an_edited_plan_stays_a_plan()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        var tomorrow = Iso(Today.AddDays(1));
        (string, string)[] renfo = [("Parts[0].Type", "accessory"), ("Parts[0].Description", "Renfo")];

        var saved = await browser.Post(Proposal, token, [("Date", tomorrow), .. renfo]);

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var card = saved.Headers.Location!.OriginalString;
        Assert.StartsWith("Modifier", (await Page(browser, card)).QuerySelector("main .session-head a.btn")!.TextContent.Trim(), StringComparison.Ordinal);

        var past = await (await browser.Post(Html.EditPath(card), token, [("Date", Iso(Today.AddDays(-1))), .. renfo])).ReadHtml();
        Assert.Equal("#date", past.QuerySelector(".error-summary a")!.GetAttribute("href"));
        var scored = await (await browser.Post(Html.EditPath(card), token, ("Date", tomorrow), ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "10"), ("Parts[0].Description", "x"), ("Parts[0].Rounds", "1"))).ReadHtml();
        Assert.Equal("#p1-rounds", scored.QuerySelector(".error-summary a")!.GetAttribute("href"));

        Assert.Equal(HttpStatusCode.Redirect, (await browser.Post(Html.EditPath(card), token, [("Date", tomorrow), .. renfo])).StatusCode);
        Assert.NotNull((await Page(browser, card)).QuerySelector("main .stack-sm .tag"));
    }

    // #306
    [Fact]
    public async Task A_planned_Renfo_is_named_after_the_skillsets_of_its_skills()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var card = (await SubmitAsShown(browser, Proposal)).Headers.Location!.OriginalString;

        const string name = "Renfo Tirage + Poussée et anneaux";
        var list = await Page(browser, card);
        Assert.Equal(name, Heading(list));
        Assert.True(list.QuerySelectorAll("main section.card h2.part-label").Length > 1);
        var id = Html.SessionId(card);
        var delete = await Page(browser, $"/sessions/{id}/delete");
        var parts = list.QuerySelectorAll("main section.card h2.part-label").Length;
        Assert.EndsWith($" · {name}", delete.QuerySelector("main input[data-outbox-detail]")!.GetAttribute("value"), StringComparison.Ordinal);
        Assert.Contains($"{parts} parties : {name}", delete.QuerySelectorAll("main .card p").Select(p => p.TextContent));
        var run = await Page(browser, $"/sessions/{id}/run");
        Assert.EndsWith($" · {name}", run.QuerySelector("#run-finish input[data-outbox-detail]")!.GetAttribute("value"), StringComparison.Ordinal);
        var form = await Page(browser, Html.EditPath(card));
        Assert.Equal(name, form.QuerySelector("form#session-form")!.GetAttribute("data-renfo-name"));
    }

    // #306
    [Fact]
    public async Task The_name_stays_when_the_movements_change_and_once_done_and_another_part_follows_it()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        var row = await MovementId("db row");
        var card = (await browser.Post("/sessions/plan?skill=ring-row", token,
            ("Date", Iso(Today.AddDays(1))), ("Parts[0].Type", "accessory"), ("Parts[0].Description", "Renfo"))).Headers.Location!.OriginalString;
        Assert.Equal("Renfo Tirage", Heading(await Page(browser, card)));

        await browser.Post(Html.EditPath(card), token, ("Date", Iso(Today.AddDays(1))),
            ("Parts[0].Type", "accessory"), ("Parts[0].Movements[0]", row), ("Parts[0].Reps[0]", "12"));
        Assert.Equal("Renfo Tirage", Heading(await Page(browser, card)));

        // Moved to today, the plan is due: saving it next validates it, and it may then hold a scored part.
        await browser.Post(Html.EditPath(card), token, ("Date", Minute(LocalNow.AddMinutes(1))),
            ("Parts[0].Type", "accessory"), ("Parts[0].Movements[0]", row), ("Parts[0].Reps[0]", "12"));
        var done = await browser.Post(Html.EditPath(card), token, ("Date", Minute(LocalNow)),
            ("Parts[0].Type", "accessory"), ("Parts[0].Times", "4"), ("Parts[0].Movements[0]", row), ("Parts[0].Reps[0]", "12"),
            ("Parts[1].Type", "for_time"), ("Parts[1].Description", "x"), ("Parts[1].Outcome", "capped"), ("Parts[1].CapMin", "15"), ("Parts[1].RepsMissing", "40"));
        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);
        var list = await Page(browser, card);
        Assert.Null(list.QuerySelector("main .stack-sm .tag"));
        Assert.Equal("Renfo Tirage + For Time · cap 15′", Heading(list));
    }

    // #306
    [Fact]
    public async Task A_Renfo_entered_by_hand_is_named_by_its_parts()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", Minute(LocalNow)), ("Parts[0].Type", "accessory"), ("Parts[0].Description", "x"), ("Parts[0].Times", "2"));

        var card = saved.Headers.Location!.OriginalString;
        var list = await Page(browser, card);
        Assert.Equal("2× Renfo", Heading(list));
        Assert.Equal("", (await Page(browser, Html.EditPath(card))).QuerySelector("form#session-form")!.GetAttribute("data-renfo-name"));
    }

    /// <summary>What heads the page of the session.</summary>
    private static string Heading(IHtmlDocument page) => page.QuerySelector("main h1")!.TextContent;

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>A page; a proposal in its long form, which the tests of the form read (ADR 0056).</summary>
    private static async Task<IHtmlDocument> Page(HttpClient browser, string path) => await Steps(browser, path.StartsWith("/sessions/plan?", StringComparison.Ordinal) ? path + "&form=full" : path);

    private static async Task<IHtmlDocument> Steps(HttpClient browser, string path) => await (await browser.Get(path)).ReadHtml();

    /// <summary>What the steps start from, then the fields of its parts, as the script sends them.</summary>
    private static JsonElement Given(IHtmlDocument page) => JsonElement.Parse(page.QuerySelector("#steps-form")!.GetAttribute("data-session")!);

    private static (string, string)[] FieldsOf(JsonElement given) => [.. given.GetProperty("parts").EnumerateArray().SelectMany((part, i) => part.GetProperty("fields").EnumerateArray().Select(f => ($"Parts[{i}].{f[0].GetString()}", f[1].GetString()!)))];

    private static string TokenOf(IHtmlDocument page) => page.QuerySelector("#steps-form input[name=__RequestVerificationToken]")!.GetAttribute("value")!;

    /// <summary>A saved plan as its correction opens on it: its name and its parts.</summary>
    private static async Task<string> Saved(HttpClient browser, HttpResponseMessage saved)
    {
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var form = (await Steps(browser, $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/edit")).QuerySelector("#steps-form")!;
        return form.GetAttribute("data-renfo-name") + JsonElement.Parse(form.GetAttribute("data-session")!).GetProperty("parts").GetRawText();
    }

    /// <summary>Posts the form of a page back with every value it shows, as a browser would.</summary>
    private static async Task<HttpResponseMessage> SubmitAsShown(HttpClient browser, string path) =>
        await Submit(browser, path, await Page(browser, path));

    /// <summary>Presses a button of the form as shown, and reads the page that comes back.</summary>
    private static async Task<IHtmlDocument> Act(HttpClient browser, string path, IHtmlDocument page, string action) =>
        await (await Submit(browser, path, page, ("Action", action))).ReadHtml();

    private static async Task<HttpResponseMessage> Submit(HttpClient browser, string path, IHtmlDocument page, params (string, string)[] pressed)
    {
        var fields = new List<(string, string)>();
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

        return await browser.Post(path, await browser.AntiforgeryToken("/sessions/new"), [.. fields, .. pressed]);
    }

    private async Task<string> MovementId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken)).ToString();
    }

    private async Task<int> Sessions()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM sessions").SingleAsync(TestContext.Current.CancellationToken);
    }
}
