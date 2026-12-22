using System.Globalization;
using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #530, ADR 0046: plan a Renfo to raise the PR of one or two lifts, from the PR board.
public class LiftRenfoTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    private static string Minute(DateTime at) => at.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    [Fact]
    public async Task The_sheet_of_the_PR_board_offers_to_plan_a_Renfo_under_the_PR_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");

        var page = await Page(browser, "/prs");

        var renfo = page.QuerySelector("dialog[data-sheet] a[href='/prs/renfo']")!;
        Assert.Equal("Renfo", renfo.QuerySelector(".row-title")!.TextContent);
        Assert.EndsWith("#i-dumbbell", renfo.QuerySelector("use")!.GetAttribute("href"), StringComparison.Ordinal);
        Assert.EndsWith("#i-trophy", page.QuerySelector("dialog[data-sheet] a[href='/prs/session'] use")!.GetAttribute("href"), StringComparison.Ordinal);
        Assert.Contains("id=\"i-dumbbell\"", await (await browser.Get("/assets/icons.svg")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_picker_offers_only_the_lifts_with_supports_and_names_where_each_1RM_comes_from()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        await Record(browser, "front squat", 3, "82.5");
        await Record(browser, "power clean", 1, "67.5");

        var page = await Page(browser, "/prs/renfo");

        Assert.Equal("Renfo Haltéro · étape 1 sur 2", page.QuerySelector("main .eyebrow")!.TextContent);
        Assert.Equal("Quel PR faire monter ?", Plain(page.QuerySelector("main h1")!.TextContent));
        var offered = MovementSeed.LoadCatalogue().All.Where(m => m.IsLift && m.SupportedBy.Count > 0).Select(m => m.Name).Order().ToList();
        Assert.Equal(offered, Boxes(page).Select(b => b.GetAttribute("data-name")!).Order());
        Assert.DoesNotContain("Thruster", offered);
        Assert.DoesNotContain("Overhead squat", offered);
        Assert.Equal("2", page.QuerySelector("main [data-max-picks]")!.GetAttribute("data-max-picks"));
        // The legend of the three signs, above the tiles (#681, mockup #698).
        Assert.Equal(["Ton PR", "≈Estimé d’après un autre lift", "Départ, facile pour débuter"], page.QuerySelectorAll("main .lc-legend li").Select(li => li.TextContent));

        // An own record: the star, « PR ». The 3RM is told as such.
        Assert.Equal("PR 105 kg", Plain(Note(page, "Back squat")));
        Assert.NotNull(Tile(page, "Back squat").QuerySelector(".tag.tag-pr .icon use[href$='#i-star']"));
        Assert.Equal("PR 3RM 82,5 kg", Plain(Note(page, "Front squat")));
        // An estimate from another lift: the outlined « ≈ », named for a screen reader.
        Assert.Equal("≈Estimé 77,5 kg", Plain(Note(page, "Clean")));
        Assert.Equal("true", Tile(page, "Clean").QuerySelector(".tag > [aria-hidden]")!.GetAttribute("aria-hidden"));
        Assert.Equal("Estimé ", Tile(page, "Clean").QuerySelector(".tag .visually-hidden")!.TextContent);
        // Nothing to estimate the bench press from: the sprout of its starting base, the Femme column with no choice in the profile.
        Assert.Equal("Départ 20 kg", Plain(Note(page, "Bench press")));
        Assert.NotNull(Tile(page, "Bench press").QuerySelector(".tag.tag-start .icon use[href$='#i-sprout']"));
        // Every lift can be chosen, none is locked.
        Assert.All(Boxes(page), box =>
        {
            Assert.False(box.HasAttribute("disabled"), box.GetAttribute("data-name"));
            Assert.Null(box.GetAttribute("data-locked"));
        });
        Assert.DoesNotContain("Aucun PR", page.Body!.TextContent, StringComparison.Ordinal);

        Assert.Equal("PR 105 kg", Plain(Card(page, "Back squat").QuerySelector(".lift-max")!.TextContent));
        Assert.StartsWith("1RM : 105 kg, le ", Plain(Card(page, "Back squat").QuerySelector(".muted.small")!.TextContent), StringComparison.Ordinal);
        Assert.EndsWith("Le renfo part de 85 %.", Plain(Card(page, "Back squat").QuerySelector(".muted.small")!.TextContent), StringComparison.Ordinal);
        // The card carries the tag of its tile: the star and « 3RM 82,5 kg », then the sentence with the 1RM it gives.
        Assert.Equal("PR 3RM 82,5 kg", Plain(Card(page, "Front squat").QuerySelector(".lift-max")!.TextContent));
        Assert.Equal(Plain(Note(page, "Front squat")), Plain(Card(page, "Front squat").QuerySelector(".lift-max")!.TextContent));
        Assert.Equal("≈Estimé 77,5 kg", Plain(Card(page, "Clean").QuerySelector(".lift-max")!.TextContent));
        Assert.StartsWith("1RM estimé d’après ton 3RM : ≈ 91 kg", Plain(Card(page, "Front squat").QuerySelector(".muted.small")!.TextContent), StringComparison.Ordinal);
        Assert.StartsWith("1RM estimé d’après ton Power clean : ≈ ", Plain(Card(page, "Clean").QuerySelector(".muted.small")!.TextContent), StringComparison.Ordinal);
        Assert.EndsWith("Le renfo part de 80 %.", Plain(Card(page, "Clean").QuerySelector(".muted.small")!.TextContent), StringComparison.Ordinal);
        Assert.Equal("Pas encore de PR : base de départ de 20 kg, facile pour débuter. Le renfo part de 85 %.", Plain(Card(page, "Bench press").QuerySelector(".muted.small")!.TextContent));
        Assert.Equal("Départ 20 kg", Plain(Card(page, "Bench press").QuerySelector(".lift-max")!.TextContent));
        // The sentence of a card wraps: it is not the heading's lift-max, which never does (a defect at 320 px).
        Assert.All(page.QuerySelectorAll("main [data-chosen] p.muted.small"), p => Assert.DoesNotContain("lift-max", p.ClassName, StringComparison.Ordinal));
        Assert.Equal("Ce lift dépend surtout de la technique : le renfo construit la force, la technique se travaille avec la barre.", Plain(Card(page, "Clean").QuerySelector(".hint")!.TextContent));
        Assert.Null(Card(page, "Back squat").QuerySelector(".hint"));
    }

    [Fact]
    public async Task With_no_PR_at_all_every_lift_offered_starts_from_its_base_in_the_column_of_the_profile()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var women = await Page(browser, "/prs/renfo");
        await browser.Post("/profile?handler=Sex", await browser.AntiforgeryToken("/profile"), ("Sex", "men"));
        var men = await Page(browser, "/prs/renfo");

        var offered = MovementSeed.LoadCatalogue().All.Where(m => m.IsLift && m.SupportedBy.Count > 0).ToList();
        Assert.Equal(15, offered.Count);
        foreach (var lift in offered)
        {
            // The same table as docs/reference/renfo-loads.md: one base for each lift offered, a test fails when one has none.
            var (homme, femme) = (LiftStart.Base(Movement.KeyOf(lift.Name), Sex.Men)!.Value, LiftStart.Base(Movement.KeyOf(lift.Name), Sex.Women)!.Value);
            Assert.Equal($"Départ {femme.ToString("0.##", CultureInfo.GetCultureInfo("fr-FR"))} kg", Plain(Note(women, lift.Name)));
            Assert.Equal($"Départ {homme.ToString("0.##", CultureInfo.GetCultureInfo("fr-FR"))} kg", Plain(Note(men, lift.Name)));
            Assert.False(Box(women, lift.Name).HasAttribute("disabled"), lift.Name);
        }

        Assert.Equal("Départ 25 kg", Plain(Note(women, "Back squat")));
        Assert.Equal("Départ 40 kg", Plain(Note(men, "Back squat")));
    }

    [Fact]
    public async Task With_a_Back_squat_PR_only_the_Deadlift_can_be_chosen_with_the_estimate_of_the_PR_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        var deadlift = await LiftId("deadlift");

        var picker = await Page(browser, "/prs/renfo");
        Assert.Equal("≈Estimé 120 kg", Plain(Note(picker, "Deadlift")));
        Assert.False(Box(picker, "Deadlift").HasAttribute("disabled"));
        Assert.Equal($"/sessions/plan?lift={deadlift}", (await browser.Get($"/prs/renfo?lift={deadlift}&step=plan")).Headers.Location!.OriginalString);

        var card = (await Page(browser, $"/sessions/plan?lift={deadlift}")).QuerySelector("main section.card[aria-label='Deadlift']")!;
        Assert.Equal("≈Estimé 120 kg", Plain(card.QuerySelector(".lift-max")!.TextContent));
        Assert.Equal("1RM estimé d’après ton Back squat.", Plain(card.QuerySelector(".lift-head + p.muted.small")!.TextContent));
        // 85 % of 120 kg is 102 kg, to the nearest 2.5 kg.
        Assert.Equal("4 × 3 à 102,5 kg · 85 % de ton 1RM estimé · cible 3 à 5 reps · repos 3 min", Plain(card.QuerySelector("p:has(strong)")!.TextContent));
        Assert.Equal(["Échauffement", "Travail", "Estimation"], card.QuerySelectorAll(".lc-legend li").Select(li => li.TextContent));
        Assert.All(card.QuerySelectorAll(".effort"), e => Assert.EndsWith("du 1RM estimé, de la marge", e.GetAttribute("aria-label")!, StringComparison.Ordinal));
        Assert.Null(card.QuerySelector(".alert"));
    }

    [Fact]
    public async Task A_lift_with_a_base_is_planned_with_the_loads_of_its_base_never_called_a_1RM_or_a_PR()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await browser.Post("/profile?handler=Sex", await browser.AntiforgeryToken("/profile"), ("Sex", "men"));
        var bench = await LiftId("bench press");

        var page = await Page(browser, $"/sessions/plan?lift={bench}");

        var card = page.QuerySelector("main section.card[aria-label='Bench press']")!;
        Assert.Equal("Départ 35 kg", Plain(card.QuerySelector(".lift-max")!.TextContent));
        Assert.NotNull(card.QuerySelector(".lift-max .tag.tag-start"));
        // 85 % of 35 kg is 29.75 kg: 30 kg. The first warm-up set would be 17.5 kg, under the bar: 20 kg.
        Assert.Equal("4 × 3 à 30 kg · 85 % de ta base de départ · cible 3 à 5 reps · repos 3 min", Plain(card.QuerySelector("p:has(strong)")!.TextContent));
        Assert.Equal(["5 × 20 kg", "1 min 30", "3 × 25 kg", "1 min 30", "3 × 30 kg", "3 min", "3 × 30 kg", "3 min", "3 × 30 kg", "3 min", "3 × 30 kg"],
            card.QuerySelectorAll(".tile-scheme").Select(t => Plain(t.TextContent)));
        Assert.Equal("Séries faciles ? Ajoute du poids", Plain(card.QuerySelector(".alert-title")!.TextContent));
        Assert.Equal(["Échauffement", "Travail", "Ta base de départ"], card.QuerySelectorAll(".lc-legend li").Select(li => li.TextContent));
        Assert.Contains("Base de départ 35 kg", Plain(card.QuerySelector("svg.load-chart")!.GetAttribute("aria-label")!), StringComparison.Ordinal);
        Assert.Contains("Départ 35 kg", card.QuerySelector("svg.load-chart .lc-label")!.TextContent, StringComparison.Ordinal);
        Assert.All(card.QuerySelectorAll(".effort"), e => Assert.Contains("de la base de départ", e.GetAttribute("aria-label")!, StringComparison.Ordinal));
        Assert.Equal("Ton premier PR de Bench press remplacera cette base.", card.QuerySelector("p.muted.small:last-of-type")!.TextContent);
        Assert.DoesNotContain("1RM", Plain(card.TextContent), StringComparison.Ordinal);
        Assert.DoesNotContain("PR actuel", card.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_base_of_a_saved_plan_is_never_a_record_nor_a_PR_nor_a_1RM_anywhere_else()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var bench = await LiftId("bench press");
        var path = $"/sessions/plan?lift={bench}";
        var boardBefore = (await Page(browser, "/prs")).QuerySelector("main")!.TextContent;

        var saved = await Submit(browser, path, await Page(browser, path), ("Date", Minute(LocalNow.AddMinutes(1))));

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            Assert.Equal(0, await db.RepMaxRecords.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken));
            var force = (await db.Sessions.IgnoreQueryFilters().Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets).SingleAsync(TestContext.Current.CancellationToken))
                .Parts.OfType<StrengthPart>().Single();
            // The plan holds loads, never the base itself, and none under the bar.
            Assert.All(force.Sets, set => Assert.True(set.LoadKg >= 20));
        }

        // The PR board is as before, and the PR session picker still says the lift has no PR.
        Assert.Equal(boardBefore, (await Page(browser, "/prs")).QuerySelector("main")!.TextContent);
        Assert.Equal("Pas encore de PR", Plain(Plain(Box(await Page(browser, "/prs/session"), "Bench press").ParentElement!.QuerySelector(".pick-note")!.TextContent)));
        // The page of the planned session shows no PR, no 1RM and no effort pill against one.
        var session = await Page(browser, saved.Headers.Location!.OriginalString);
        Assert.Null(session.QuerySelector("main .tag-pr"));
        Assert.Null(session.QuerySelector("main .effort"));
        Assert.DoesNotContain("1RM", session.QuerySelector("main")!.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("PR", session.QuerySelector("main")!.TextContent.Replace("PRs", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_loads_of_the_supports_do_not_use_the_estimate_or_the_base_of_the_lift()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        var deadlift = await LiftId("deadlift");
        var bench = await LiftId("bench press");

        // The Bench press starts from a base of 20 kg (Femme) or 35 kg (Homme), the Deadlift from 120 kg estimated from the Back squat PR.
        // Their supports are loaded from the athlete's records only, so the base changes nothing for them: Femme and Homme agree.
        var femme = await SupportLines(browser, bench);
        var deadliftSupports = await SupportLines(browser, deadlift);
        await browser.Post("/profile?handler=Sex", await browser.AntiforgeryToken("/profile"), ("Sex", "men"));
        var homme = await SupportLines(browser, bench);
        Assert.NotEmpty(femme);
        Assert.Equal(femme, homme);
        // The Back squat PR still loads the Back squat that supports the Deadlift; nothing is loaded from the estimate of the Deadlift.
        Assert.Contains(deadliftSupports, l => l.Name == "Back squat" && l.Value != "");
        Assert.DoesNotContain(deadliftSupports, l => l.Name is "Farmer carry" or "Wrist curl" && l.Value != "");

        // With a real PR of the Bench press, the supports loaded from it change: only the athlete's own 1RM is lent to them.
        await Record(browser, "bench press", 1, "80");
        Assert.NotEqual(femme, await SupportLines(browser, bench));
    }

    /// <summary>The supports of the plan of a lift, each with the load the form prefills ("" for none).</summary>
    private async Task<List<(string Name, string Value)>> SupportLines(HttpClient browser, Guid lift)
    {
        var page = await Page(browser, $"/sessions/plan?lift={lift}");
        var lines = new List<(string, string)>();
        foreach (var part in page.QuerySelectorAll("form#session-form section.part").Skip(2))
        {
            var movements = part.QuerySelectorAll("input[name*='].Movements[']").Select(i => i.GetAttribute("value")!).ToList();
            foreach (var qty in part.QuerySelectorAll("input[name$='.Line']"))
            {
                var prefix = qty.GetAttribute("name")![..^".Line".Length];
                lines.Add((await MovementName(movements[int.Parse(qty.GetAttribute("value")!, CultureInfo.InvariantCulture)]), (part.QuerySelector($"[name='{prefix}.Value']") as IHtmlInputElement)?.Value ?? ""));
            }
        }

        return lines;
    }

    [Fact]
    public async Task One_or_two_lifts_with_a_1RM_lead_to_the_plan_page_and_anything_else_is_refused()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        await Record(browser, "deadlift", 1, "130");
        await Record(browser, "strict press", 1, "45");
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        var press = await LiftId("strict press");
        var bench = await LiftId("bench press");
        var thruster = await LiftId("thruster");

        // A lift without a PR is chosen like another (#681).
        Assert.Equal($"/sessions/plan?lift={bench}", (await browser.Get($"/prs/renfo?lift={bench}&step=plan")).Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get($"/sessions/plan?lift={bench}")).StatusCode);

        Assert.Equal($"/sessions/plan?lift={deadlift}&lift={squat}", (await browser.Get($"/prs/renfo?lift={deadlift}&lift={squat}&step=plan")).Headers.Location!.OriginalString);
        Assert.Equal($"/sessions/plan?lift={squat}", (await browser.Get($"/prs/renfo?lift={squat}&step=plan")).Headers.Location!.OriginalString);

        foreach (var refused in new[]
        {
            "step=plan",
            $"lift={squat}&lift={deadlift}&lift={press}&step=plan",
            $"lift={squat}&lift={squat}&step=plan",
            $"lift={thruster}&step=plan",
            $"lift={Guid.NewGuid()}&step=plan",
        })
        {
            var response = await browser.Get("/prs/renfo?" + refused);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull((await response.ReadHtml()).QuerySelector("main .alert-error"));
        }

        // The plan page reads its address again: anything that is not such a choice leads back to the picker.
        foreach (var address in new[]
        {
            $"lift={thruster}",
            $"lift={squat}&lift={deadlift}&lift={press}",
            $"lift={squat}&skill=ring-row",
            "lift=x",
        })
        {
            Assert.Equal("/prs/renfo", (await browser.Get("/sessions/plan?" + address)).Headers.Location!.OriginalString);
        }
    }

    [Fact]
    public async Task The_plan_opens_with_the_lift_as_a_Force_part_then_its_supports_with_no_type_to_choose()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        var squat = await LiftId("back squat");

        var page = await Page(browser, $"/sessions/plan?lift={squat}");

        Assert.Equal("Renfo Haltéro · étape 2 sur 2 · suggestion", page.QuerySelector("main .eyebrow")!.TextContent);
        Assert.Equal("Ton renfo", page.QuerySelector("main h1")!.TextContent);
        Assert.Contains(page.QuerySelectorAll("main p.muted"), p => p.TextContent == "Renfo Back squat");
        Assert.Equal($"/prs/renfo?lift={squat}", page.QuerySelector("main .back-title a")!.GetAttribute("href"));
        Assert.Null(page.QuerySelector("main a[href^='/sessions/plan/types']"));
        Assert.Contains("dont 10 min d'échauffement", page.QuerySelector("main .plan-summary")!.TextContent, StringComparison.Ordinal);

        var card = page.QuerySelector("main section.card[aria-label='Back squat']")!;
        Assert.Equal("Force · 20 min · le lift", card.QuerySelector(".eyebrow")!.TextContent);
        Assert.Equal("PR 105 kg", Plain(card.QuerySelector(".lift-max")!.TextContent).Trim());
        Assert.Null(card.QuerySelector(".lift-head + p.muted.small"));
        Assert.Equal("4 × 3 à 90 kg · 85 % de ton 1RM · cible 3 à 5 reps · repos 3 min", Plain(card.QuerySelector("p:has(strong)")!.TextContent));
        Assert.NotNull(card.QuerySelector("svg.load-chart"));
        Assert.Equal(["Échauffement", "Travail", "PR actuel"], card.QuerySelectorAll(".lc-legend li").Select(li => li.TextContent));
        Assert.Equal(["5 × 52,5 kg", "1 min 30", "3 × 72,5 kg", "1 min 30", "3 × 90 kg", "3 min", "3 × 90 kg", "3 min", "3 × 90 kg", "3 min", "3 × 90 kg"],
            card.QuerySelectorAll(".tile-scheme").Select(s => Plain(s.TextContent)));
        // The effort pills of the app (ADR 0021): the share of the 1RM of each load once rounded to 2.5 kg.
        Assert.Equal(["50 %", "69 %", "86 %", "86 %", "86 %", "86 %"], card.QuerySelectorAll(".effort").Select(e => Plain(e.QuerySelector(".effort-label")!.TextContent).Trim()));

        // The form: the warm-up, the Force part of the lift with its cap, then Renfo parts of its supports, never a squat variant.
        var types = page.PartTypes().ToList();
        Assert.Equal(["accessory", "strength"], types.Take(2));
        Assert.InRange(types.Count, 3, 4);
        Assert.All(types.Skip(2), t => Assert.Equal("accessory", t));
        Assert.Equal("20", page.QuerySelector("#partie-2 input[name='Parts[1].ForceCapMin']")!.GetAttribute("value"));
        var catalogue = MovementSeed.LoadCatalogue();
        var family = catalogue.Find("back squat")!.VariantOf;
        foreach (var part in page.QuerySelectorAll("section.part").Skip(2))
        {
            foreach (var line in part.QuerySelectorAll("input[name*='].Movements[']"))
            {
                var name = await MovementName(line.GetAttribute("value")!);
                Assert.NotEqual("Back squat", name);
                Assert.True(catalogue.Find(Movement.KeyOf(name)) is not { IsRest: false } seed || seed.VariantOf is null || seed.VariantOf != family, name);
            }
        }

        Assert.Equal(0, await Sessions());
    }

    [Fact]
    public async Task Two_lifts_that_interfere_are_warned_about_with_a_link_to_keep_the_first()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        await Record(browser, "deadlift", 1, "130");
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");

        var page = await Page(browser, $"/sessions/plan?lift={squat}&lift={deadlift}");

        Assert.Contains(page.QuerySelectorAll("main p.muted"), p => p.TextContent == "Renfo Back squat, Deadlift");
        var warn = page.QuerySelector("main .alert-warn")!;
        Assert.Equal("Lifts qui se gênent", warn.QuerySelector(".alert-title")!.TextContent);
        Assert.Equal("Back squat et Deadlift : les deux font travailler les hanches et le bas du dos. Le Deadlift, fait en second, sera fait fatigué : garde-le pour un autre renfo, ou choisis un lift du haut du corps.",
            Plain(warn.QuerySelectorAll("p")[1].TextContent));
        var keep = warn.QuerySelector("a")!;
        Assert.Equal("Garder seulement Back squat", keep.TextContent);
        Assert.Equal($"/sessions/plan?lift={squat}", keep.GetAttribute("href"));
        // Nothing is reordered: the squat first, then the deadlift, each a Force part.
        Assert.Equal(["Back squat", "Deadlift"], page.QuerySelectorAll("main section.card[aria-label]").Select(s => s.GetAttribute("aria-label")));
        Assert.Equal(["accessory", "strength", "strength", "accessory"], page.PartTypes());
    }

    [Fact]
    public async Task A_lift_that_technique_limits_says_so_and_is_worked_in_doubles_from_its_estimate()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "power clean", 1, "67.5");
        var clean = await LiftId("clean");

        var page = await Page(browser, $"/sessions/plan?lift={clean}");

        var info = page.QuerySelector("main .alert:not(.alert-warn):not(.alert-error)")!;
        Assert.Equal("Le Clean dépend surtout de la technique", info.QuerySelector(".alert-title")!.TextContent);
        var card = page.QuerySelector("main section.card[aria-label='Clean']")!;
        Assert.Equal("≈Estimé 77,5 kg", Plain(card.QuerySelector(".lift-max")!.TextContent));
        Assert.Equal("1RM estimé d’après ton Power clean.", Plain(card.QuerySelector(".lift-head + p.muted.small")!.TextContent));
        Assert.Matches(@"^5 × 2 à [\d,]+ kg · 80 % de ton 1RM estimé · cible 2 à 4 reps · repos 2 min$", Plain(card.QuerySelector("p:has(strong)")!.TextContent));
        Assert.Equal(["Échauffement", "Travail", "Estimation"], card.QuerySelectorAll(".lc-legend li").Select(li => li.TextContent));
    }

    [Fact]
    public async Task A_support_changes_at_random_or_by_hand_as_for_skills_and_never_to_the_lift()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        await Record(browser, "deadlift", 1, "130");
        var squat = await LiftId("back squat");
        var path = $"/sessions/plan?lift={squat}";
        var page = await Page(browser, path);
        Assert.NotNull(page.QuerySelector("#partie-3 .has-die > #p3-mv1-random"));
        Assert.Empty(page.QuerySelectorAll("#partie-2 .die"));
        var first = Line(page);

        var drawn = await Act(browser, path, page, "mv-random-3-1");
        Assert.NotEqual(first, Line(drawn));
        Assert.NotEqual(squat.ToString(), Line(drawn));
        Assert.NotNull(drawn.QuerySelector("input[name='Parts[2].Drawn']"));
        Assert.Equal("p3-mv1-random", Assert.Single(drawn.QuerySelectorAll(".die-rolled")).Id);

        var row = await LiftId("deadlift");
        var picked = await Act(browser, path, await Act(browser, path, drawn, "mv-edit-3-1"), $"mv-swap-3-{row}");
        Assert.Equal(row.ToString(), Line(picked));
        // Every movement of a Renfo for a lift works for strength (ADR 0046): 5 sets of 5 for one that can take it.
        Assert.Equal("5", picked.QuerySelector("input#p3-mv1-reps")!.GetAttribute("value"));
        Assert.Equal(0, await Sessions());

        static string Line(IHtmlDocument document) => document.QuerySelector("input[name='Parts[2].Movements[0]']")!.GetAttribute("value")!;
    }

    [Fact]
    public async Task The_saved_plan_keeps_its_lifts_and_is_named_after_them_on_the_list_the_run_and_the_form()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        var squat = await LiftId("back squat");
        var path = $"/sessions/plan?lift={squat}";

        var saved = await Submit(browser, path, await Page(browser, path), ("Date", Minute(LocalNow.AddMinutes(1))));

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            var session = await db.Sessions.IgnoreQueryFilters().Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets).SingleAsync(TestContext.Current.CancellationToken);
            Assert.True(session.IsPlanned);
            Assert.Equal([squat], session.PlannedLifts);
            Assert.Empty(session.PlannedSkills);
            var force = session.Parts.OfType<StrengthPart>().Single();
            Assert.Equal(20 * 60, force.CapSeconds);
            Assert.Equal([(5, 52.5m, true), (3, 72.5m, true), (3, 90m, false), (3, 90m, false), (3, 90m, false), (3, 90m, false)],
                force.Sets.OrderBy(s => s.Position).Select(s => ((int)s.Reps, s.LoadKg, s.IsWarmup)));
            Assert.Equal(1, await db.RepMaxRecords.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken));
        }

        var card = saved.Headers.Location!.OriginalString;
        var id = Html.SessionId(card);
        const string name = "Renfo Back squat + Force 20′";
        Assert.Equal(name, (await Page(browser, card)).QuerySelector("main h1")!.TextContent);
        var list = await Page(browser, "/sessions");
        Assert.StartsWith(name + ", ", list.QuerySelector($"main a.stretched[href$='{id}']")!.TextContent, StringComparison.Ordinal);
        var run = await Page(browser, $"/sessions/{id}/run");
        // The run plays the rests the plan shows between the sets of the lift (#711), and those alone.
        Assert.Equal(["90", "90", "180", "180", "180"], run.QuerySelectorAll("[data-between-sets=true]").Select(s => s.GetAttribute("data-seconds")));
        // The run and the deletion name the Force part their own way, after the name of the Renfo.
        Assert.Contains(" · Renfo Back squat + ", run.QuerySelector("#run-finish input[data-outbox-detail]")!.GetAttribute("value"), StringComparison.Ordinal);
        Assert.Contains(" · Renfo Back squat + ", (await Page(browser, $"/sessions/{id}/delete")).QuerySelector("main input[data-outbox-detail]")!.GetAttribute("value"), StringComparison.Ordinal);
        Assert.Equal("Renfo Back squat", (await Page(browser, Html.EditPath(card))).QuerySelector("form#session-form")!.GetAttribute("data-renfo-name"));
    }

    // #714: the line of a hold asks for its load, says where it comes from, and tells the time to hold.
    [Theory]
    [InlineData("front squat", "80", "50", "", "65 % de ton 1RM en Front squat, 80 kg.")]
    [InlineData("back squat", "90", "50", "true", "Estimée d’après ton Back squat (90 kg), faute de PR en Front squat. Enregistre-le pour une charge plus juste.")]
    [InlineData(null, null, "", "", "Aucun PR pour la calculer. Prends une charge que tu tiens 30 s sans relâcher le dos ; la barre à vide, 20 kg, convient pour commencer.")]
    public async Task A_Front_rack_hold_is_proposed_with_its_load_or_asks_for_it(string? lift, string? max, string load, string estimated, string hint)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "clean", 1, "70");
        if (lift is not null)
        {
            await Record(browser, lift, 1, max!);
        }

        var path = $"/sessions/plan?lift={await LiftId("clean")}";
        var page = await WithHold(browser, path);

        var line = page.QuerySelector("main .mv-item[data-name='Front rack hold']")!;
        Assert.Equal(("30 à 45 s", load, estimated), (line.GetAttribute("data-hold"), line.GetAttribute("data-hold-proposed"), line.GetAttribute("data-hold-estimated")));
        Assert.Equal(load, line.QuerySelector(".set-value input")!.GetAttribute("value") ?? "");
        Assert.Equal("kg", line.QuerySelector("[data-unit]")!.GetAttribute("value"));
        Assert.Empty(line.QuerySelectorAll("select"));
        Assert.Equal(hint, Plain(line.QuerySelector("[data-hold-hint]")!.TextContent));
        Assert.Contains("30 à 45 s", line.QuerySelector(".computed")!.TextContent, StringComparison.Ordinal);
        // The field left empty is in sight.
        Assert.True(load.Length > 0 || line.QuerySelector(".mv-fold")!.HasAttribute("open"));

        var saved = await Submit(browser, path, page);
        var id = Html.SessionId(saved.Headers.Location!.OriginalString);
        var step = (await Page(browser, $"/sessions/{id}/run")).QuerySelectorAll("#run-plan [data-step]").First(s => s.GetAttribute("data-name") == "Front rack hold");
        Assert.Equal(("30", "45", load, "true"), (step.GetAttribute("data-seconds"), step.GetAttribute("data-max"), step.GetAttribute("data-load") ?? "", step.GetAttribute("data-loadable")));

        // Changing a plan of a later day still asks for the load of the hold, with no word on where it comes from.
        saved = await Submit(browser, path, page, ("Date", Minute(LocalNow.AddDays(1))));
        id = Html.SessionId(saved.Headers.Location!.OriginalString);
        var edited = await Page(browser, $"/sessions/{id}/edit");
        var hold = JsonElement.Parse(edited.QuerySelector("#steps-form")!.GetAttribute("data-session")!).GetProperty("parts").EnumerateArray()
            .SelectMany(p => p.GetProperty("blocks")[0].GetProperty("lines").EnumerateArray()).Single(l => l.TryGetProperty("name", out var name) && name.GetString() == "Front rack hold");
        Assert.Equal((true, """["kg"]"""), (hold.GetProperty("hold").GetBoolean(), hold.GetProperty("cols").GetRawText()));
        Assert.All(hold.GetProperty("rows").EnumerateArray(), row => Assert.Equal(load, row.GetProperty("v")[0].GetString()));
        Assert.Equal("30 à 45 s", edited.QuerySelector("[data-step=sets] [data-hold] strong")!.TextContent);
    }

    /// <summary>The proposal of this address, its last support replaced by a Front rack hold when it holds none.</summary>
    private static async Task<IHtmlDocument> WithHold(HttpClient browser, string path)
    {
        var page = await Page(browser, path);
        if (page.QuerySelector("main .mv-item[data-name='Front rack hold']") is not null)
        {
            return page;
        }

        var edit = page.QuerySelectorAll("main button[value^='mv-edit-']")[^1].GetAttribute("value")!;
        page = await Act(browser, path, page, edit);
        var pick = page.QuerySelectorAll("main button[value^='mv-swap-']").First(b => b.TextContent.Contains("Front rack hold", StringComparison.Ordinal));
        return await Act(browser, path, page, pick.GetAttribute("value")!);
    }

    // #822, ADR 0056.
    [Fact]
    public async Task The_proposal_opens_on_the_summary_with_a_card_per_lift_and_saves_the_plan_the_long_form_would()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        await Record(browser, "deadlift", 1, "130");
        var (squat, deadlift) = (await LiftId("back squat"), await LiftId("deadlift"));
        var path = $"/sessions/plan?lift={squat}&lift={deadlift}";
        var page = await Steps(browser, path);
        var given = Given(page);

        Assert.Equal("Renfo Haltéro · suggestion", given.GetProperty("eyebrow").GetString());
        Assert.Empty(page.QuerySelectorAll("[data-step=edit] a.row[data-leave]"));
        Assert.Equal($"/sessions/plan?lift={squat}", page.QuerySelector("[data-step=edit] .alert-warn a[data-leave]")!.GetAttribute("href"));
        var cards = page.QuerySelectorAll("template[data-lift]").Cast<IHtmlTemplateElement>().ToList();
        Assert.Equal([squat.ToString(), deadlift.ToString()], cards.Select(c => c.GetAttribute("data-lift")));
        // The chart is folded with the sets.
        var fold = cards[0].Content.QuerySelector("details")!;
        Assert.Equal("Graphique et 6 séries", fold.QuerySelector("summary")!.TextContent);
        Assert.False(fold.HasAttribute("open"));
        Assert.NotNull(fold.QuerySelector("svg.load-chart"));
        Assert.Single(cards[0].Content.QuerySelectorAll("svg.load-chart"));

        var steps = await Saved(browser, await browser.Post(path, TokenOf(page), [("Date", Minute(LocalNow.AddDays(1))), ("Steps", "{\"parts\":[]}"), .. FieldsOf(given)]));
        Assert.Equal(await Saved(browser, await Submit(browser, path, await Page(browser, path))), steps);
    }

    [Fact]
    public async Task The_card_of_a_lift_follows_its_sets_with_no_target()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        var squat = await LiftId("back squat");
        var path = $"/sessions/plan?lift={squat}";
        var token = TokenOf(await Steps(browser, path));
        async Task<HttpResponseMessage> Ask(Guid lift, params string[] loads) => await browser.Post(path + "&handler=Lift", token,
            [("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lifts[0]", lift.ToString()),
            ("Parts[0].Sets[0].Lift", "0"), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "52,5"), ("Parts[0].Sets[0].Warmup", "true"),
            .. loads.SelectMany((load, i) => new[] { ($"Parts[0].Sets[{i + 1}].Lift", "0"), ($"Parts[0].Sets[{i + 1}].Reps", "3"), ($"Parts[0].Sets[{i + 1}].Load", load) })]);

        var card = (await (await Ask(squat, "95", "95")).ReadHtml()).QuerySelector("[data-lift-card]")!;
        Assert.Equal("2 × 3 à 95 kg", Plain(card.QuerySelector("p > strong")!.TextContent));
        Assert.Contains("95 kg", Plain(card.QuerySelector("svg.load-chart")!.GetAttribute("aria-label")!), StringComparison.Ordinal);
        Assert.Null(card.QuerySelector(".lc-target, .lc-label-target"));
        Assert.Equal("Graphique et 3 séries", card.QuerySelector("summary")!.TextContent);
        Assert.Equal("2 séries, jusqu’à 97,5 kg", Plain((await (await Ask(squat, "95", "97,5")).ReadHtml()).QuerySelector("[data-lift-card] p > strong")!.TextContent));

        Assert.Equal(HttpStatusCode.BadRequest, (await Ask(await LiftId("deadlift"), "95")).StatusCode);
        Assert.Equal(0, await Sessions());
    }

    private static string Plain(string text) => text.Replace('\u00a0', ' ').Replace('\u202f', ' ');

    private static IEnumerable<IElement> Boxes(IHtmlDocument page) => page.QuerySelectorAll("main input[name=lift]");

    private static IElement Box(IHtmlDocument page, string lift) => Boxes(page).Single(i => i.GetAttribute("data-name") == lift);

    private static IElement Card(IHtmlDocument page, string lift) => page.QuerySelector($"main [data-chosen='{Box(page, lift).GetAttribute("value")}']")!;

    private static IElement Tile(IHtmlDocument page, string lift) => Box(page, lift).ParentElement!;

    private static string Note(IHtmlDocument page, string lift) => Box(page, lift).ParentElement!.QuerySelector(".pick-note")!.TextContent;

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

    /// <summary>Presses a button of the form as shown, and reads the page that comes back.</summary>
    private static async Task<IHtmlDocument> Act(HttpClient browser, string path, IHtmlDocument page, string action) =>
        await (await Submit(browser, path, page, ("Action", action))).ReadHtml();

    /// <summary>Posts the form of a page back with every value it shows, as a browser would; a pressed value replaces the one shown.</summary>
    private static async Task<HttpResponseMessage> Submit(HttpClient browser, string path, IHtmlDocument page, params (string Name, string Value)[] pressed)
    {
        var fields = new List<(string, string)>();
        foreach (var element in page.QuerySelectorAll("form#session-form input[name], form#session-form textarea[name], form#session-form select[name]"))
        {
            var name = element.GetAttribute("name")!;
            if (pressed.Any(p => p.Name == name))
            {
                continue;
            }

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

        return await browser.Post(path, await browser.AntiforgeryToken("/sessions/new"), [.. fields, .. pressed.Select(p => (p.Name, p.Value))]);
    }

    private async Task Record(HttpClient browser, string liftKey, int reps, string load)
    {
        var token = await browser.AntiforgeryToken("/prs/new");
        var date = DateOnly.FromDateTime(LocalNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var response = await browser.Post("/prs/new", token, ("Lift", (await LiftId(liftKey)).ToString()), ("Reps", reps.ToString(CultureInfo.InvariantCulture)), ("Load", load), ("Date", date), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<string> MovementName(string id)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.Id == Guid.Parse(id)).Select(m => m.Name).SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<int> Sessions()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM sessions").SingleAsync(TestContext.Current.CancellationToken);
    }
}
