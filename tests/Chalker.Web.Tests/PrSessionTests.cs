using System.Globalization;
using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #546, ADR 0045: plan a Force session on the lifts whose PR I want to attempt, and see which of them interfere.
public class PrSessionTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    private static string Minute(DateTime at) => at.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    [Fact]
    public async Task The_PR_board_offers_to_plan_a_PR_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");

        var action = (await Page(browser, "/prs")).QuerySelector("dialog[data-sheet] a[href='/prs/session']")!;

        Assert.Equal("Séance PR", action.QuerySelector(".row-title")!.TextContent);
        Assert.EndsWith("#i-trophy", action.QuerySelector("use")!.GetAttribute("href"), StringComparison.Ordinal);
        Assert.Contains("id=\"i-trophy\"", await (await browser.Get("/assets/icons.svg")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_picker_shows_every_seeded_lift_by_family_with_its_PR_an_estimate_or_none_and_stops_at_three()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        await Record(browser, "front squat", 3, "82.5");
        await Record(browser, "clean", 1, "80");

        var page = await Page(browser, "/prs/session");

        Assert.Equal("Séance PR · étape 1 sur 2", page.QuerySelector("main .eyebrow")!.TextContent);
        Assert.Equal(["Squat", "Deadlift", "Press", "Clean", "Snatch"], page.QuerySelectorAll("main h2.lift-group-title").Select(h => h.TextContent));
        Assert.Equal(24, page.QuerySelectorAll("main input[name=lift]").Length);
        Assert.Equal(24, page.QuerySelectorAll("main label.pick svg.lift-picto").Length);
        Assert.Equal("3", page.QuerySelector("main [data-max-picks]")!.GetAttribute("data-max-picks"));
        Assert.Equal("PR 105 kg", Note(page, "Back squat"));
        Assert.Equal("3RM 82,5 kg", Note(page, "Front squat"));
        Assert.Equal("PR 80 kg", Note(page, "Clean"));
        // Power clean is estimated from the clean by the ratios of ADR 0020, with no record of its own.
        Assert.Equal("Estimation 67,5 kg", Note(page, "Power clean"));
        // The snatch from the clean (80 x 0.76 = 60.8, rounded down), by a link of lift-links.md.
        Assert.Equal("Estimation 60 kg", Note(page, "Snatch"));
        Assert.Equal("Pas encore de PR", Note(page, "Bench press"));
        Assert.Equal("Pas encore de PR", Note(page, "Sots press"));
        // Without the script there is no search and no card to choose the reps: the script shows them.
        Assert.True(page.QuerySelector("[data-lift-search]")!.HasAttribute("hidden"));
        Assert.True(page.QuerySelector("[data-chosen-list]")!.HasAttribute("hidden"));
    }

    [Fact]
    public async Task A_lift_that_is_dropped_is_attempted_at_1RM_only_and_the_others_at_1_3_or_5()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var page = await Page(browser, "/prs/session");

        Assert.Equal(["1"], Reps(page, "Snatch"));
        Assert.Equal(["1"], Reps(page, "Push jerk"));
        Assert.Equal(["1", "3", "5"], Reps(page, "Back squat"));
        Assert.Equal(["1", "3", "5"], Reps(page, "Sots press"));
        Assert.Equal("Haltérophilie : 1RM seulement.", Plain(Card(page, "Snatch").QuerySelector(".hint")!.TextContent));
        Assert.Null(Card(page, "Back squat").QuerySelector(".hint"));
    }

    [Fact]
    public async Task Each_rep_count_says_the_load_to_beat_or_the_estimate_it_comes_from()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        await Record(browser, "back squat", 3, "95");
        await Record(browser, "front squat", 5, "70");

        var page = await Page(browser, "/prs/session");

        var squat = Card(page, "Back squat").QuerySelectorAll("input[type=radio]").ToDictionary(i => i.GetAttribute("value")!, i => i.GetAttribute("data-beat")!);
        Assert.StartsWith("À battre : 105 kg, le ", Plain(squat["1"]), StringComparison.Ordinal);
        Assert.StartsWith("À battre : 95 kg, le ", Plain(squat["3"]), StringComparison.Ordinal);
        // No 5RM: estimated from the 1RM, 105 × 30 / 35 = 90 kg.
        Assert.Equal("Pas de 5RM. Estimation d’après ton 1RM : ≈ 90 kg", squat["5"].Replace('\u00a0', ' '));
        // No 1RM of the front squat: from its 5RM, 70 × 35 / 30 = 81.7 kg.
        Assert.Equal("Pas de 1RM. Estimation d’après ton 5RM : ≈ 80 kg", Card(page, "Front squat").QuerySelector("input[value='1']")!.GetAttribute("data-beat")!.Replace('\u00a0', ' '));
        Assert.Equal("Pas encore de PR : la séance part de la barre à vide.", Plain(Card(page, "Snatch").QuerySelector("[data-beat-line]")!.TextContent));
    }

    [Fact]
    public async Task Every_tile_names_the_lifts_it_interferes_with_by_level_and_every_chosen_lift_says_why()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, "/prs/session");

        var squat = Box(page, "Back squat");
        var ids = page.QuerySelectorAll("input[name=lift]").ToDictionary(i => i.GetAttribute("data-name")!, i => i.GetAttribute("value")!);
        var strong = squat.GetAttribute("data-gene")!.Split(' ');
        var moderate = squat.GetAttribute("data-gene-mod")!.Split(' ');
        Assert.Contains(ids["Front squat"], strong);
        Assert.Contains(ids["Clean and jerk"], strong);
        Assert.Contains(ids["Snatch"], strong);
        Assert.DoesNotContain(ids["Deadlift"], strong);
        Assert.Contains(ids["Deadlift"], moderate);
        Assert.Contains(ids["Power clean"], moderate);
        Assert.DoesNotContain(ids["Bench press"], strong.Concat(moderate));
        Assert.Empty((Box(page, "Bench press").GetAttribute("data-gene") + Box(page, "Bench press").GetAttribute("data-gene-mod")).Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).Intersect([ids["Back squat"], ids["Deadlift"]]));

        var why = JsonSerializer.Deserialize<Dictionary<string, string>>(Card(page, "Back squat").GetAttribute("data-why")!)!;
        Assert.Equal("Gêne Front squat : c’est le même mouvement, un squat", why[ids["Front squat"]].Replace('\u00a0', ' '));
        Assert.Equal("Peut gêner Deadlift : les deux font travailler les hanches et le bas du dos", why[ids["Deadlift"]].Replace('\u00a0', ' '));
        Assert.Equal("Gêne Back squat : le Snatch contient un squat", JsonSerializer.Deserialize<Dictionary<string, string>>(Card(page, "Snatch").GetAttribute("data-why")!)![ids["Back squat"]].Replace('\u00a0', ' '));
        // The script says it with these words, so that it holds none.
        var picker = page.QuerySelector("[data-pr-picker]")!;
        Assert.Equal("Gêne {0}", picker.GetAttribute("data-text-strong"));
        Assert.Equal("Peut gêner {0}", picker.GetAttribute("data-text-moderate"));
        Assert.Equal("tes {0} lifts", picker.GetAttribute("data-text-many"));
    }

    [Fact]
    public async Task The_search_words_of_a_tile_are_its_name_its_family_and_its_movement()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, "/prs/session");

        var keywords = page.QuerySelectorAll("main li[data-keywords]").ToDictionary(li => li.QuerySelector(".pick-name")!.TextContent, li => li.GetAttribute("data-keywords")!);
        Assert.Contains("squat", keywords["Back squat"], StringComparison.Ordinal);
        Assert.Contains("épaulé", keywords["Power clean"], StringComparison.Ordinal);
        Assert.Contains("arraché", keywords["Snatch"], StringComparison.Ordinal);
        Assert.Equal("24 lifts", page.QuerySelector("#lift-q-status")!.TextContent);
        Assert.Equal("Chercher un lift", page.QuerySelector("label[for=lift-q]")!.TextContent);
    }

    [Fact]
    public async Task One_to_three_lifts_lead_to_the_plan_page_in_the_order_of_the_choice_and_anything_else_is_refused()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        var snatch = await LiftId("snatch");
        var press = await LiftId("strict press");
        var clean = await LiftId("clean");

        var chosen = await browser.Get($"/prs/session?lift={deadlift}&lift={squat}&reps-{squat}=5&reps-{deadlift}=3&step=plan");
        Assert.Equal($"/sessions/plan/pr?lift={deadlift}:3&lift={squat}:5", chosen.Headers.Location!.OriginalString);

        // 1RM is the rep count of a lift that does not say.
        Assert.Equal($"/sessions/plan/pr?lift={squat}:1", (await browser.Get($"/prs/session?lift={squat}&step=plan")).Headers.Location!.OriginalString);

        foreach (var refused in new[]
        {
            "step=plan",
            $"lift={squat}&lift={deadlift}&lift={snatch}&lift={press}&step=plan",
            $"lift={snatch}&reps-{snatch}=3&step=plan",
            $"lift={squat}&reps-{squat}=2&step=plan",
            $"lift={squat}&lift={squat}&step=plan",
            $"lift={Guid.NewGuid()}&step=plan",
            $"lift={clean}&reps-{clean}=5&step=plan",
        })
        {
            var response = await browser.Get("/prs/session?" + refused);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull((await response.ReadHtml()).QuerySelector("main .alert-error"));
        }

        // A refusal keeps what was ticked.
        var kept = await Page(browser, $"/prs/session?lift={squat}&lift={deadlift}&lift={snatch}&lift={press}&reps-{squat}=3&step=plan");
        Assert.Equal(4, kept.QuerySelectorAll("input[name=lift][checked]").Length);
        Assert.True(Card(kept, "Back squat").QuerySelector("input[value='3']")!.HasAttribute("checked"));
        Assert.False(Card(kept, "Back squat").HasAttribute("hidden"));
        Assert.True(Card(kept, "Bench press").HasAttribute("hidden"));
    }

    [Fact]
    public async Task The_plan_page_is_a_Force_part_per_lift_with_its_cap_the_load_to_aim_at_and_the_date()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        await Record(browser, "deadlift", 3, "120");
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        var snatch = await LiftId("snatch");

        var page = await Page(browser, $"/sessions/plan/pr?lift={squat}:1&lift={deadlift}:3&lift={snatch}:1&form=full");

        Assert.Equal("Séance PR · étape 2 sur 2 · suggestion", page.QuerySelector("main .eyebrow")!.TextContent);
        Assert.Equal("Back squat 1RM, Deadlift 3RM, Snatch 1RM", page.QuerySelector("main > div > p.muted")!.TextContent);
        Assert.Equal(["strength", "strength", "strength"], page.PartTypes().ToList());
        Assert.Equal([squat.ToString(), deadlift.ToString(), snatch.ToString()], page.QuerySelectorAll("select[name$='.Lifts[0]'] option[selected]").Select(o => o.GetAttribute("value")));
        Assert.Equal(["20", "15", "20"], page.QuerySelectorAll("input[name$='.ForceCapMin'], input[id$='fcap-min'], input[id$='-fcap']").Select(i => i.GetAttribute("value")).Where(v => v is not null));
        // The ramp, the attempts and the target of each lift (ADR 0045): a Force part of its own sets, the warm-up ones flagged.
        Assert.Equal(["5", "3", "1", "1", "1", "1", "5", "3", "2", "3", "3", "3", "1"], page.QuerySelectorAll("input[name*='.Sets['][name$='].Reps']").Select(i => i.GetAttribute("value")));
        Assert.Equal(["52,5", "72,5", "90", "100", "105", "107,5", "60", "85", "102,5", "117,5", "122,5", "20", "30"], page.QuerySelectorAll("input[name*='.Sets['][name$='].Load']").Select(i => i.GetAttribute("value")));
        Assert.Equal([true, true, true, false, false, false, true, true, true, false, false, true, false], page.QuerySelectorAll("input[type=checkbox][name*='.Sets['][name$='].Warmup']").Select(i => i.HasAttribute("checked")));
        Assert.Equal(["Force · 20 min · 1RM", "Force · 15 min · 3RM", "Force · 20 min · 1RM"], page.QuerySelectorAll("main section.card .eyebrow").Select(e => e.TextContent));
        Assert.Equal("Cible : 107,5 kg", Plain(page.QuerySelector("main section.card strong")!.TextContent));
        Assert.Equal("≈ 55 min · 3 lifts", page.QuerySelector("main > div > p > strong")!.TextContent);
        var date = page.QuerySelector("input#date")!;
        Assert.Equal((Minute(LocalNow), DateOnly.FromDateTime(LocalNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00"), (date.GetAttribute("value"), date.GetAttribute("min")));
        Assert.Equal("Planifier", page.QuerySelector(".actionbar button")!.TextContent.Trim());
        Assert.Equal($"/prs/session?lift={squat}&reps-{squat}=1&lift={deadlift}&reps-{deadlift}=3&lift={snatch}&reps-{snatch}=1", page.QuerySelector("main .back-title a")!.GetAttribute("href"));
        Assert.Equal(0, await Sessions());
    }

    [Fact]
    public async Task A_recorded_PR_shows_its_chart_with_the_dashed_PR_line_and_target_its_tiles_with_rests_and_the_gain()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");

        var page = await Page(browser, $"/sessions/plan/pr?lift={await LiftId("back squat")}:1&form=full");
        var card = page.QuerySelector("main section.card")!;

        Assert.Equal("PR 105 kg", card.QuerySelector(".lift-max")!.TextContent);
        Assert.Equal("+2,5 kg", Plain(card.QuerySelector(".delta-up")!.TextContent));
        var chart = card.QuerySelector("svg.load-chart")!;
        Assert.Equal(6, chart.QuerySelectorAll("circle.lc-pt").Length);
        Assert.Equal(3, chart.QuerySelectorAll("circle.lc-pt-warmup").Length);
        Assert.Single(chart.QuerySelectorAll("circle.lc-target"));
        Assert.Equal(["PR actuel 105 kg"], chart.QuerySelectorAll("text.lc-label:not(.lc-label-target)").Select(t => t.TextContent));
        Assert.Equal("Cible 107,5 kg", chart.QuerySelector("text.lc-label-target")!.TextContent);
        Assert.NotNull(chart.QuerySelector("line.lc-pr"));
        Assert.NotNull(chart.QuerySelector("rect.lc-effort-reserve"));
        Assert.Equal("1 × 107,5 kg, cible, à 14,8 min", Plain(chart.QuerySelector("circle.lc-target title")!.TextContent));
        Assert.Contains("1 × 107,5 kg. PR actuel 105 kg.", Plain(chart.GetAttribute("aria-label")!), StringComparison.Ordinal);
        Assert.Equal(["Échauffement", "Travail", "Cible, ton PR potentiel", "PR actuel"], card.QuerySelectorAll("ul.lc-legend li").Select(li => li.TextContent));
        // The sets as the tiles of the session view, the rests as tiles too, the target standing out.
        var tiles = card.QuerySelectorAll("ul.tiles li.tile").ToList();
        Assert.Equal(11, tiles.Count);
        Assert.Equal(["5 × 52,5 kg", "1 min 30", "3 × 72,5 kg", "1 min 30", "1 × 90 kg", "3 min", "1 × 100 kg", "3 min", "1 × 105 kg", "3 min", "1 × 107,5 kg"], tiles.Select(t => Plain(t.QuerySelector(".tile-scheme")!.TextContent)));
        Assert.Equal(["Repos"], tiles.Select(t => t.QuerySelector(".tile-name")!.TextContent).Where(n => n != "Back squat").Distinct());
        Assert.Equal("50 %", Plain(tiles[0].QuerySelector(".effort-label")!.TextContent).Replace('\u202f', ' '));
        Assert.Equal("Cible", tiles[^1].QuerySelector(".tag-pr")!.TextContent);
        Assert.Equal("Éch.", tiles[0].QuerySelector(".tag")!.TextContent);
    }

    [Fact]
    public async Task A_lift_without_a_record_shows_an_estimate_from_another_lift_labelled_with_its_source_and_an_open_ramp()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");

        var page = await Page(browser, $"/sessions/plan/pr?lift={await LiftId("clean")}:1&form=full");
        var card = page.QuerySelector("main section.card")!;

        Assert.Equal("≈ 70 kg Estimation", Plain(card.QuerySelector(".lift-max")!.TextContent).Replace("  ", " "));
        Assert.Equal("Pas encore de 1RM. Estimé d’après ton Back squat, arrondi en dessous.", card.QuerySelector("p.muted")!.TextContent);
        Assert.Equal(["35", "50", "55", "62,5", "65", "70", "72,5", "72,5"], page.QuerySelectorAll("input[name*='.Sets['][name$='].Load']").Select(i => i.GetAttribute("value")));
        var chart = card.QuerySelector("svg.load-chart")!;
        Assert.Equal(["Estimation 70 kg"], chart.QuerySelectorAll("text.lc-label:not(.lc-label-target)").Select(t => t.TextContent));
        Assert.Equal(2, chart.QuerySelectorAll("circle.lc-pt-open").Length);
        Assert.NotNull(chart.QuerySelector("polyline.lc-line-open"));
        Assert.Null(card.QuerySelector(".delta-up"));
        Assert.Contains("Si facile", card.QuerySelectorAll("ul.tiles .tag").Select(t => t.TextContent));
        Assert.Equal("Estimation", card.QuerySelectorAll("ul.lc-legend li")[^1].TextContent);
        // The picker says the same.
        var picker = await Page(browser, "/prs/session");
        Assert.Equal("Estimation 70 kg", Note(picker, "Clean"));
        Assert.Equal("Pas de 1RM. Estimation d’après ton Back squat : ≈ 70 kg", Plain(Card(picker, "Clean").QuerySelector("[data-beat-line]")!.TextContent));
    }

    [Fact]
    public async Task A_lift_with_nothing_to_estimate_from_shows_the_first_PR_protocol_and_plans_the_bar_then_the_first_set()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Page(browser, $"/sessions/plan/pr?lift={await LiftId("sots press")}:3&lift={await LiftId("hang power snatch")}:1&form=full");
        var cards = page.QuerySelectorAll("main section.card").ToList();

        Assert.Equal("Premier PR", cards[0].QuerySelector(".lift-max")!.TextContent);
        Assert.StartsWith("Rien pour l’estimer", Plain(cards[0].QuerySelector("p.muted")!.TextContent), StringComparison.Ordinal);
        Assert.Equal(["10 × 20 kg, barre à vide", "Séries de 3 : +5 kg s’il te reste 5 reps ou plus, +2,5 kg avec 2 à 4", "Repos 2 min, 3 min quand il te reste 3 reps ou moins", "Arrête quand il te reste 0 ou 1 rep, ou à un raté : c’est ton 3RM."], cards[0].QuerySelectorAll("ol li").Select(li => Plain(li.TextContent)));
        Assert.Equal(6, cards[0].QuerySelectorAll("svg.load-chart circle.lc-pt").Length);
        Assert.Null(cards[0].QuerySelector("svg.load-chart .lc-pr"));
        Assert.Null(cards[0].QuerySelector("svg.load-chart .lc-effort-reserve"));
        Assert.Equal(["10 × 20 kg", "2 min", "3 × 25 kg"], cards[0].QuerySelectorAll("ul.tiles .tile-scheme").Select(t => Plain(t.TextContent)));
        Assert.Equal(["10", "3", "3", "1"], page.QuerySelectorAll("input[name*='.Sets['][name$='].Reps']").Select(i => i.GetAttribute("value")));
        // A lift that is dropped: a single, from the empty bar.
        Assert.Equal(["20", "25", "20", "30"], page.QuerySelectorAll("input[name*='.Sets['][name$='].Load']").Select(i => i.GetAttribute("value")));
        Assert.Equal(["3 × 20 kg", "2 min", "1 × 30 kg"], cards[1].QuerySelectorAll("ul.tiles .tile-scheme").Select(t => Plain(t.TextContent)));
    }

    [Fact]
    public async Task The_warm_up_sets_are_not_flagged_when_the_feature_is_off()
    {
        _app.Settings["Chalker:Features:Warmup"] = "false";
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");

        var page = await Page(browser, $"/sessions/plan/pr?lift={await LiftId("back squat")}:1&form=full");

        Assert.Equal(6, page.QuerySelectorAll("input[name*='.Sets['][name$='].Load']").Length);
        Assert.Null(page.QuerySelector("input[type=hidden][name$='].Warmup']"));
        Assert.Null(page.QuerySelector("input[type=checkbox][name$='].Warmup']"));
    }

    [Fact]
    public async Task The_plan_page_warns_of_the_chosen_lifts_that_interfere_naming_them_and_reorders_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var front = await LiftId("front squat");
        var deadlift = await LiftId("deadlift");
        var bench = await LiftId("bench press");

        var page = await Page(browser, $"/sessions/plan/pr?lift={squat}:1&lift={front}:1&lift={deadlift}:1&form=full");

        var alert = page.QuerySelector("main .alert-warn")!;
        Assert.Equal("Lifts qui se gênent", alert.QuerySelector(".alert-title")!.TextContent);
        var pairs = alert.QuerySelectorAll("p:not(.alert-title)").Select(p => p.TextContent.Replace('\u00a0', ' ')).ToList();
        Assert.Equal(
            ["Back squat et Front squat : c’est le même mouvement, un squat. Mieux vaut les faire un autre jour.",
                "Back squat et Deadlift : les deux font travailler les hanches et le bas du dos. Le lift fait en second peut en pâtir : commence par le plus technique, ou celui qui compte le plus.",
                "Front squat et Deadlift : les deux font travailler les hanches et le bas du dos. Le lift fait en second peut en pâtir : commence par le plus technique, ou celui qui compte le plus."],
            pairs);
        Assert.Equal([squat.ToString(), front.ToString(), deadlift.ToString()], page.QuerySelectorAll("select[name$='.Lifts[0]'] option[selected]").Select(o => o.GetAttribute("value")));

        // Lifts that do not interfere give no warning.
        Assert.Null((await Page(browser, $"/sessions/plan/pr?lift={squat}:1&lift={bench}:3&form=full")).QuerySelector("main .alert-warn"));
        Assert.Null((await Page(browser, $"/sessions/plan/pr?lift={squat}:1&form=full")).QuerySelector("main .alert-warn"));
    }

    [Fact]
    public async Task An_address_that_is_not_a_choice_leads_back_to_the_picker()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var snatch = await LiftId("snatch");

        foreach (var path in new[]
        {
            "/sessions/plan/pr",
            $"/sessions/plan/pr?lift={squat}",
            $"/sessions/plan/pr?lift={squat}:2",
            $"/sessions/plan/pr?lift={snatch}:3",
            $"/sessions/plan/pr?lift={squat}:1&lift={squat}:3",
            $"/sessions/plan/pr?lift={Guid.NewGuid()}:1",
            $"/sessions/plan/pr?lift={squat}:1&lift={snatch}:1&lift={await LiftId("deadlift")}:1&lift={await LiftId("clean")}:1",
        })
        {
            Assert.Equal("/prs/session", (await browser.Get(path)).Headers.Location!.OriginalString);
        }
    }

    [Fact]
    public async Task The_plan_is_saved_as_a_planned_session_with_a_Force_part_per_lift_and_is_run_like_any_plan()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        var path = $"/sessions/plan/pr?lift={squat}:1&lift={deadlift}:5&form=full";
        var page = await Page(browser, path);
        var date = Minute(LocalNow.AddMinutes(1));

        // The page's own values, as the browser posts them.
        var fields = page.QuerySelectorAll("#session-form input[name], #session-form select[name], #session-form textarea[name]")
            .Where(f => f is not IHtmlInputElement { Type: "checkbox" or "radio" } || ((IHtmlInputElement)f).IsChecked)
            .Where(f => f.GetAttribute("name") is not ("__RequestVerificationToken" or "Date"))
            .Select(f => (f.GetAttribute("name")!, (f is IHtmlSelectElement s ? s.Value : f is IHtmlTextAreaElement t ? t.Value : f.GetAttribute("value")) ?? ""))
            .Append(("Date", date)).ToArray();
        var saved = await browser.Post(path, await browser.AntiforgeryToken(path), fields);

        Assert.True(saved.StatusCode == HttpStatusCode.Redirect, string.Join(" | ", (await saved.ReadHtml()).QuerySelectorAll(".error-summary li").Select(li => li.TextContent)) + " :: " + string.Join(",", fields.Select(f => f.Item1 + "=" + f.Item2)));
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var session = await db.Sessions.IgnoreQueryFilters().Include(s => s.Parts).ThenInclude(p => ((Chalker.Domain.StrengthPart)p).Sets).SingleAsync(TestContext.Current.CancellationToken);
        Assert.True(session.IsPlanned);
        Assert.Empty(session.PlannedSkills);
        var parts = session.Parts.Cast<Chalker.Domain.StrengthPart>().OrderBy(p => p.Position).ToList();
        Assert.Equal([20 * 60, 15 * 60], parts.Select(p => p.CapSeconds));
        // The squat: the ramp, the attempts and the target of its PR, warm-up sets flagged.
        var squatSets = parts[0].Sets.OrderBy(x => x.Position).ToList();
        Assert.Equal([(5, 52.5m, true), (3, 72.5m, true), (1, 90m, true), (1, 100m, false), (1, 105m, false), (1, 107.5m, false)], squatSets.Select(x => ((int)x.Reps, x.LoadKg, x.IsWarmup)));
        // The deadlift has no 5RM: estimated from the squat (105 x 1.15 = 120.75 as a 1RM, 103.5 as a 5RM, rounded down to 102.5), with its open ramp.
        var deadliftSets = parts[1].Sets.OrderBy(x => x.Position).ToList();
        Assert.Equal([(3, 52.5m, true), (2, 72.5m, true), (1, 82.5m, true), (5, 90m, false), (5, 97.5m, false), (5, 102.5m, false), (5, 105m, false), (5, 107.5m, false)], deadliftSets.Select(x => ((int)x.Reps, x.LoadKg, x.IsWarmup)));
        Assert.All(parts.SelectMany(x => x.Sets), x => Assert.Equal(x.MovementId == squat ? squat : deadlift, x.MovementId));
        // A plan makes no record before it is done (ADR 0045).
        Assert.Equal(1, await db.RepMaxRecords.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken));
        // The run plays the rests the plan shows (#711): those of a record, then those of an estimate.
        var run = await (await browser.Get($"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run")).ReadHtml();
        Assert.Equal(["90", "90", "180", "180", "180", "90", "90", "120", "120", "120", "120", "120"],
            run.QuerySelectorAll("[data-between-sets=true]").Select(s => s.GetAttribute("data-seconds")));
    }

    // #821, ADR 0056: the summary of the steps, what it starts from, and the card of a lift whose sets were changed.
    [Fact]
    public async Task The_plan_opens_on_the_summary_with_a_card_per_lift_and_saves_the_plan_the_long_form_would()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        var squat = await LiftId("back squat");
        var press = await LiftId("sots press");
        var path = $"/sessions/plan/pr?lift={squat}:1&lift={press}:3";
        var page = await Page(browser, path);
        var form = page.QuerySelector("#steps-form")!;
        var given = JsonElement.Parse(form.GetAttribute("data-session")!);

        Assert.Equal(("yes", "yes", "new"), (form.GetAttribute("data-proposing"), form.GetAttribute("data-outbox-never"), form.GetAttribute("data-edit")));
        Assert.Equal(("Séance PR", "Séance PR · suggestion", "edit"), (given.GetProperty("title").GetString(), given.GetProperty("eyebrow").GetString(), given.GetProperty("opens").GetString()));
        Assert.Null(page.QuerySelector("#session-form"));
        Assert.Equal(path + "&form=full", page.QuerySelector("noscript a.btn-primary")!.GetAttribute("href"));
        Assert.Equal($"/prs/session?lift={squat}&reps-{squat}=1&lift={press}&reps-{press}=3", page.QuerySelector("[data-step=edit] .back-title a")!.GetAttribute("href"));
        Assert.Equal(DateOnly.FromDateTime(LocalNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00", page.QuerySelector("#date")!.GetAttribute("min"));
        // One card per lift, in the order chosen, its chart and what explains it included.
        var cards = page.QuerySelectorAll("template[data-lift]").Cast<IHtmlTemplateElement>().ToList();
        Assert.Equal([squat.ToString(), press.ToString()], cards.Select(c => c.GetAttribute("data-lift")));
        Assert.Equal("Cible : 107,5 kg", Plain(cards[0].Content.QuerySelector("strong")!.TextContent));
        Assert.NotNull(cards[0].Content.QuerySelector("svg.load-chart .lc-target"));
        Assert.False(cards[0].Content.QuerySelector("details")!.HasAttribute("open"));
        Assert.Equal(4, cards[1].Content.QuerySelectorAll("ol li").Length);

        // Sent back as it was read: the plan of the long form.
        var parts = given.GetProperty("parts").EnumerateArray().ToList();
        Assert.Equal(2, parts.Count);
        var fields = parts.SelectMany((part, i) => part.GetProperty("fields").EnumerateArray().Select(f => ($"Parts[{i}].{f[0].GetString()}", f[1].GetString()!))).ToArray();
        var token = page.QuerySelector("#steps-form input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        var refused = await (await browser.Post(path, token, [("Date", Minute(LocalNow.AddDays(-1))), ("Steps", "{\"parts\":[]}"), .. fields])).ReadHtml();
        Assert.Equal("date", Assert.Single(refused.QuerySelectorAll("[data-refused] li")).GetAttribute("data-field"));
        Assert.NotNull(refused.QuerySelector("#steps-form"));
        Assert.Equal(0, await Sessions());

        var saved = await browser.Post(path, token, [("Date", Minute(LocalNow)), ("Steps", "{\"parts\":[]}"), .. fields]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var steps = await SavedPlan();
        Assert.Equal("20: 5x52.5w 3x72.5w 1x90w 1x100 1x105 1x107.5 | 15 search: 10x20w 3x25", steps);

        var full = await Page(browser, path + "&form=full");
        var typed = full.QuerySelectorAll("#session-form input[name], #session-form select[name], #session-form textarea[name]")
            .Where(f => f is not IHtmlInputElement { Type: "checkbox" or "radio" } || ((IHtmlInputElement)f).IsChecked)
            .Where(f => f.GetAttribute("name") is not "__RequestVerificationToken")
            .Select(f => (f.GetAttribute("name")!, (f is IHtmlSelectElement s ? s.Value : f is IHtmlTextAreaElement t ? t.Value : f.GetAttribute("value")) ?? "")).ToArray();
        Assert.Equal(HttpStatusCode.Redirect, (await browser.Post(path, token, typed)).StatusCode);
        Assert.Equal(steps, await SavedPlan());
    }

    [Fact]
    public async Task The_card_of_a_lift_follows_its_sets_and_nothing_is_saved()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "105");
        var squat = await LiftId("back squat");
        var path = $"/sessions/plan/pr?lift={squat}:1";
        var token = (await Page(browser, path)).QuerySelector("#steps-form input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        async Task<HttpResponseMessage> Ask(Guid lift, string last) => await browser.Post(path + "&handler=Lift", token,
            ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lifts[0]", lift.ToString()),
            ("Parts[0].Sets[0].Lift", "0"), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "52,5"), ("Parts[0].Sets[0].Warmup", "true"),
            ("Parts[0].Sets[1].Lift", "0"), ("Parts[0].Sets[1].Reps", "1"), ("Parts[0].Sets[1].Load", last));

        var card = (await (await Ask(squat, "110")).ReadHtml()).QuerySelector("[data-lift-card]")!;
        Assert.Equal("Cible : 110 kg", Plain(card.QuerySelector("strong")!.TextContent));
        Assert.Equal("+5 kg", Plain(card.QuerySelector(".delta-up")!.TextContent));
        Assert.Contains("1 × 110 kg. PR actuel 105 kg.", Plain(card.QuerySelector("svg.load-chart")!.GetAttribute("aria-label")!), StringComparison.Ordinal);
        Assert.Equal(["5 × 52,5 kg", "3 min", "1 × 110 kg"], card.QuerySelectorAll("ul.tiles .tile-scheme").Select(t => Plain(t.TextContent)));

        var none = (await (await Ask(squat, "105")).ReadHtml()).QuerySelector("[data-lift-card]")!;
        Assert.Equal("Aucune série ne bat ton PR.", none.QuerySelector("strong")!.TextContent);
        Assert.Null(none.QuerySelector(".lc-target, .lc-label-target, .delta-up"));

        // Not a lift of this proposal, or a load no plan takes.
        Assert.Equal(HttpStatusCode.BadRequest, (await Ask(await LiftId("deadlift"), "110")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Ask(squat, "")).StatusCode);
        Assert.Equal(0, await Sessions());
    }

    /// <summary>The last plan saved: the cap, « search » for a first PR, then the sets of each part.</summary>
    private async Task<string> SavedPlan()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var sessions = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Sessions.IgnoreQueryFilters().AsNoTracking()
            .Include(s => s.Parts).ThenInclude(p => ((Chalker.Domain.StrengthPart)p).Sets).Where(s => s.IsPlanned).ToListAsync(TestContext.Current.CancellationToken);
        var last = sessions.MaxBy(s => s.Id)!;
        return string.Join(" | ", last.Parts.Cast<Chalker.Domain.StrengthPart>().OrderBy(p => p.Position).Select(p => $"{p.CapSeconds / 60}{(p.FirstPrSearch ? " search" : "")}: "
            + string.Join(' ', p.Sets.OrderBy(x => x.Position).Select(x => FormattableString.Invariant($"{x.Reps}x{x.LoadKg:0.##}{(x.IsWarmup ? "w" : "")}")))));
    }

    private static string Plain(string text) => text.Replace('\u00a0', ' ');

    private static IElement Box(IHtmlDocument page, string lift) => page.QuerySelectorAll("main input[name=lift]").Single(i => i.GetAttribute("data-name") == lift);

    private static IElement Card(IHtmlDocument page, string lift)
    {
        var id = Box(page, lift).GetAttribute("value")!;
        return page.QuerySelector($"main [data-chosen='{id}']")!;
    }

    private static string Note(IHtmlDocument page, string lift) => Box(page, lift).ParentElement!.QuerySelector(".pick-note")!.TextContent;

    private static List<string> Reps(IHtmlDocument page, string lift) => [.. Card(page, lift).QuerySelectorAll("input[type=radio]").Select(i => i.GetAttribute("value")!)];

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path) => await (await browser.Get(path)).ReadHtml();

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

    private async Task<int> Sessions()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM sessions").SingleAsync(TestContext.Current.CancellationToken);
    }
}
