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

        var action = (await Page(browser, "/prs")).QuerySelector("main .actionbar a[href='/prs/session']")!;

        Assert.Equal("Prévoir une séance PR", action.TextContent.Trim());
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
        Assert.Equal("Pas encore de PR", Note(page, "Snatch"));
        Assert.Equal("Pas encore de PR", Note(page, "Bench press"));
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
        Assert.Equal("Pas de 5RM. Estimé d’après tes autres max : ≈ 90 kg", squat["5"].Replace('\u00a0', ' '));
        // No 1RM of the front squat: from its 5RM, 70 × 35 / 30 = 81.7 kg.
        Assert.Equal("Pas de 1RM. Estimé d’après tes autres max : ≈ 80 kg", Card(page, "Front squat").QuerySelector("input[value='1']")!.GetAttribute("data-beat")!.Replace('\u00a0', ' '));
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

        var page = await Page(browser, $"/sessions/plan/pr?lift={squat}:1&lift={deadlift}:3&lift={snatch}:1");

        Assert.Equal("Séance PR · étape 2 sur 2 · suggestion", page.QuerySelector("main .eyebrow")!.TextContent);
        Assert.Equal("Back squat 1RM, Deadlift 3RM, Snatch 1RM", page.QuerySelector("main > div > p.muted")!.TextContent);
        Assert.Equal(["strength", "strength", "strength"], page.PartTypes().ToList());
        Assert.Equal([squat.ToString(), deadlift.ToString(), snatch.ToString()], page.QuerySelectorAll("select[name$='.Lifts[0]'] option[selected]").Select(o => o.GetAttribute("value")));
        Assert.Equal(["20", "15", "20"], page.QuerySelectorAll("input[name$='.ForceCapMin'], input[id$='fcap-min'], input[id$='-fcap']").Select(i => i.GetAttribute("value")).Where(v => v is not null));
        Assert.Equal(["1", "3", "1"], page.QuerySelectorAll("input[name$='.Sets[0].Reps']").Select(i => i.GetAttribute("value")));
        // The load to beat plus 2.5 % rounded to 2.5 kg, at least 2.5 kg more; a lift with nothing to go on, the bar.
        Assert.Equal(["107,5", "122,5", "20"], page.QuerySelectorAll("input[name$='.Sets[0].Load']").Select(i => i.GetAttribute("value")));
        Assert.Equal(["Force · 20 min · 1RM", "Force · 15 min · 3RM", "Force · 20 min · 1RM"], page.QuerySelectorAll("main section.card .eyebrow").Select(e => e.TextContent));
        Assert.Equal("Cible : 107,5 kg", Plain(page.QuerySelector("main section.card strong")!.TextContent));
        var cards = page.QuerySelectorAll("main section.card strong");
        Assert.Equal("Départ : 20 kg, la barre à vide", Plain(cards[cards.Length - 1].TextContent));
        var date = page.QuerySelector("input#date")!;
        Assert.Equal((Minute(LocalNow), DateOnly.FromDateTime(LocalNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00"), (date.GetAttribute("value"), date.GetAttribute("min")));
        Assert.Equal("Planifier", page.QuerySelector(".actionbar button")!.TextContent.Trim());
        Assert.Equal($"/prs/session?lift={squat}&reps-{squat}=1&lift={deadlift}&reps-{deadlift}=3&lift={snatch}&reps-{snatch}=1", page.QuerySelector("main .back-title a")!.GetAttribute("href"));
        Assert.Equal(0, await Sessions());
    }

    [Fact]
    public async Task The_plan_page_warns_of_the_chosen_lifts_that_interfere_naming_them_and_reorders_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var front = await LiftId("front squat");
        var deadlift = await LiftId("deadlift");
        var bench = await LiftId("bench press");

        var page = await Page(browser, $"/sessions/plan/pr?lift={squat}:1&lift={front}:1&lift={deadlift}:1");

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
        Assert.Null((await Page(browser, $"/sessions/plan/pr?lift={squat}:1&lift={bench}:3")).QuerySelector("main .alert-warn"));
        Assert.Null((await Page(browser, $"/sessions/plan/pr?lift={squat}:1")).QuerySelector("main .alert-warn"));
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
        var path = $"/sessions/plan/pr?lift={squat}:1&lift={deadlift}:5";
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
        Assert.Equal([(squat, 1, 107.5m), (deadlift, 5, 20m)], parts.Select(p => (p.Sets.Single().MovementId, p.Sets.Single().Reps, p.Sets.Single().LoadKg)));
        // A plan makes no record before it is done (ADR 0045).
        Assert.Equal(1, await db.RepMaxRecords.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.OK, (await browser.Get($"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run")).StatusCode);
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
