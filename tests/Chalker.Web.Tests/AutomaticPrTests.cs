using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #545, ADR 0045: a Force set heavier than the PR becomes a record by itself, and the session shows it.
public class AutomaticPrTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    [Fact]
    public async Task A_heavier_set_saved_from_the_form_is_recorded_told_with_its_gain_and_marked_in_the_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100", "2026-03-01");

        var saved = await Force(browser, squat, [("1", "95"), ("1", "105")]);

        Assert.Equal(["100 kg|2026-03-01", "105 kg|2026-12-03"], await Records(squat));
        // The page the save lands on tells the PR, and marks the set (#558).
        var list = await (await browser.Get(saved)).ReadHtml();
        var banner = list.QuerySelector(".alert-pr")!;
        Assert.Equal("1 nouveau PR enregistré\u202f!", banner.QuerySelector(".alert-title")!.TextContent);
        Assert.Contains("Back squat · 1RM", banner.QuerySelector("li")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("+5 kg", banner.QuerySelector("li")!.TextContent, StringComparison.Ordinal);
        var sets = list.QuerySelectorAll("main ol.sets-view li").ToList();
        Assert.Equal([false, true], sets.Select(s => s.QuerySelector(".tag-pr") is not null));
        Assert.Equal("PR", sets[1].QuerySelector(".tag-pr")!.TextContent);
        // Told once.
        Assert.Null((await (await browser.Get(saved)).ReadHtml()).QuerySelector(".alert-pr"));
    }

    [Fact]
    public async Task Only_the_heaviest_set_of_a_lift_and_rep_count_is_recorded_and_not_a_warm_up_or_an_equal_load()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        await Record(browser, deadlift, 3, "120", "2026-03-01");

        await Save(browser, ("Date", "2026-12-03"), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"),
            ("Parts[0].Lifts[0]", squat.ToString()), ("Parts[0].Lifts[1]", deadlift.ToString()),
            ("Parts[0].Sets[0].Reps", "1"), ("Parts[0].Sets[0].Load", "90"), ("Parts[0].Sets[0].Lift", "0"),
            ("Parts[0].Sets[1].Reps", "1"), ("Parts[0].Sets[1].Load", "100"), ("Parts[0].Sets[1].Lift", "0"),
            ("Parts[0].Sets[2].Reps", "2"), ("Parts[0].Sets[2].Load", "200"), ("Parts[0].Sets[2].Lift", "0"),
            ("Parts[0].Sets[3].Reps", "3"), ("Parts[0].Sets[3].Load", "120"), ("Parts[0].Sets[3].Lift", "1"));

        Assert.Equal(["100 kg|2026-12-03"], await Records(squat));
        Assert.Equal(["120 kg|2026-03-01"], await Records(deadlift));
    }

    [Fact]
    public async Task The_mark_leaves_when_a_later_record_beats_the_set()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var saved = await Force(browser, squat, [("1", "105")]);
        Assert.NotNull((await (await browser.Get(saved)).ReadHtml()).QuerySelector("main ol.sets-view .tag-pr"));

        await Record(browser, squat, 1, "110", "2026-12-10");

        Assert.Null((await (await browser.Get("/sessions")).ReadHtml()).QuerySelector("main ol.sets-view .tag-pr"));
    }

    // Found by the port of the rules to the app (#1076): the record keeps its session, whose sets have another load.
    [Fact]
    public async Task A_record_corrected_to_a_load_of_no_set_marks_nothing_and_the_sessions_still_open()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var saved = await Force(browser, squat, [("1", "105")]);
        var edit = (await (await browser.Get($"/lifts/{squat}?reps=1")).ReadHtml()).QuerySelectorAll("a").Select(a => a.GetAttribute("href")!).First(h => h.EndsWith("/edit", StringComparison.Ordinal));
        var form = await (await browser.Get(edit)).ReadHtml();

        var corrected = await browser.Post(edit, form.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value"),
            ("Version", form.QuerySelector("input[name=Version]")!.GetAttribute("value")!), ("Reps", "1"), ("Load", "107.5"), ("Date", "2026-12-03"));

        Assert.Equal(HttpStatusCode.Redirect, corrected.StatusCode);
        Assert.Equal(["107.5 kg|2026-12-03"], await Records(squat));
        var list = await browser.Get("/sessions");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Null((await list.ReadHtml()).QuerySelector("main ol.sets-view .tag-pr"));
        Assert.Equal(HttpStatusCode.OK, (await browser.Get(saved)).StatusCode);
    }

    [Fact]
    public async Task Editing_the_session_updates_its_records_and_deleting_it_deletes_them_and_the_record_shows_its_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var saved = await Force(browser, squat, [("1", "105")]);
        var link = (await (await browser.Get($"/lifts/{squat}?reps=1")).ReadHtml()).QuerySelector(".record .record-note a")!;
        Assert.Equal("Voir la séance", link.TextContent);
        Assert.Equal($"/sessions#session-{Html.SessionId(saved)}", link.GetAttribute("href"));

        var edit = Html.EditPath(saved);
        var form = await (await browser.Get(edit)).ReadHtml();
        var lowered = await browser.Post(edit, form.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value"),
            ("Version", form.QuerySelector("input[name=Version]")!.GetAttribute("value")!), ("Date", "2026-12-03T10:00"), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"),
            ("Parts[0].Lift", squat.ToString()), ("Parts[0].Sets[0].Reps", "1"), ("Parts[0].Sets[0].Load", "100"));
        Assert.Equal(HttpStatusCode.Redirect, lowered.StatusCode);
        Assert.Equal(["100 kg|2026-12-03"], await Records(squat));

        var delete = Html.DeletePath(saved);
        await browser.Post(delete, await browser.AntiforgeryToken(delete));
        Assert.Empty(await Records(squat));
    }

    [Fact]
    public async Task A_record_entered_by_hand_stays_when_the_session_is_deleted()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100", "2026-03-01");
        var saved = await Force(browser, squat, [("1", "105")]);

        var delete = Html.DeletePath(saved);
        await browser.Post(delete, await browser.AntiforgeryToken(delete));

        Assert.Equal(["100 kg|2026-03-01"], await Records(squat));
    }

    [Fact]
    public async Task The_end_of_a_run_records_the_heavier_set_and_the_end_screen_says_it_waits_for_the_send_when_offline()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Record(browser, squat, 1, "100", "2026-03-01");
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", LocalNow.AddMinutes(1).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)),
            ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", squat.ToString()),
            ("Parts[0].Sets[0].Reps", "1"), ("Parts[0].Sets[0].Load", "90"), ("Parts[0].Sets[1].Reps", "1"), ("Parts[0].Sets[1].Load", "107.5"));
        var run = $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run";
        var page = await (await browser.Get(run)).ReadHtml();
        Assert.Equal("Tes nouveaux PR seront enregistrés à l’envoi de la séance.", page.QuerySelector("#run-end p[data-outbox-offline]")!.TextContent);

        var done = await browser.Post(run, await browser.AntiforgeryToken(run), ("version", page.QuerySelector("input[name=version]")!.GetAttribute("value")!),
            ("results[0].Step", "0"), ("results[0].Reps", "1"), ("results[0].Load", "90"),
            ("results[1].Step", "1"), ("results[1].Reps", "1"), ("results[1].Load", "107.5"));

        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);
        Assert.Equal(["100 kg|2026-03-01", $"107.5 kg|{LocalNow:yyyy-MM-dd}"], await Records(squat));
        var list = await (await browser.Get("/sessions")).ReadHtml();
        Assert.Contains("+7,5 kg", list.QuerySelector(".alert-pr li")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sets_of_sessions_saved_before_are_found_and_added_all_at_once_one_by_one_or_ignored()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        var deadlift = await LiftId("deadlift");
        await Force(browser, squat, [("1", "105")], "2026-12-03");
        await Force(browser, deadlift, [("3", "130")], "2026-12-04");
        // Records made by the version before: none.
        await Exec("DELETE FROM rep_max_records");

        var board = await (await browser.Get("/prs")).ReadHtml();
        Assert.Equal("2 PR trouvés dans tes anciennes séances", board.QuerySelector("a[href='/records/offers'] .row-title")!.TextContent);

        var offers = await (await browser.Get("/records/offers")).ReadHtml();
        Assert.Equal(["Deadlift · 3RM", "Back squat · 1RM"], offers.QuerySelectorAll("main li.card h3").Select(h => h.TextContent));
        Assert.Equal("Ajouter les 2", offers.QuerySelector("main form button")!.TextContent.Trim());

        // Ignore one, add the other.
        var set = offers.QuerySelectorAll("main li.card form input[name=set]")[1].GetAttribute("value")!;
        var token = await browser.AntiforgeryToken("/records/offers");
        await browser.Post("/records/offers?handler=Decline", token, ("set", set));
        Assert.Equal(["Deadlift · 3RM"], (await (await browser.Get("/records/offers")).ReadHtml()).QuerySelectorAll("main li.card h3").Select(h => h.TextContent));
        await browser.Post("/records/offers?handler=AddAll", token);

        Assert.Equal(["130 kg|2026-12-04"], await Records(deadlift));
        Assert.Empty(await Records(squat));
        Assert.Null((await (await browser.Get("/prs")).ReadHtml()).QuerySelector("a[href='/records/offers']"));
        Assert.Equal(1, await Scalar("SELECT count(*)::int AS \"Value\" FROM rep_max_records WHERE session_id IS NOT NULL"));
    }

    [Fact]
    public async Task The_home_page_lists_the_offers_waiting_with_their_count_and_a_link_to_them()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Force(browser, squat, [("1", "105")], "2026-12-03");
        await Exec("DELETE FROM rep_max_records");

        var block = (await (await browser.Get("/")).ReadHtml()).QuerySelector("section[aria-labelledby=h-todo]")!;

        // A card of « À faire » (#1004): the count in its title, its action the link.
        var card = block.QuerySelector("article.todo-card:has(a[href='/records/offers'])")!;
        Assert.Equal("1 PR trouvé", card.QuerySelector(".item-title")!.TextContent);
        Assert.Equal("Voir les PR", card.QuerySelector("a[href='/records/offers']")!.TextContent.Trim());
    }

    [Fact]
    public async Task Adding_one_found_PR_creates_it_linked_to_its_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");
        await Force(browser, squat, [("1", "105")], "2026-12-03");
        await Exec("DELETE FROM rep_max_records");
        var offers = await (await browser.Get("/records/offers")).ReadHtml();

        await browser.Post("/records/offers?handler=Add", await browser.AntiforgeryToken("/records/offers"), ("set", offers.QuerySelector("main li.card input[name=set]")!.GetAttribute("value")!));

        Assert.Equal(["105 kg|2026-12-03"], await Records(squat));
        Assert.Equal(1, await Scalar("SELECT count(*)::int AS \"Value\" FROM rep_max_records WHERE session_id IS NOT NULL"));
    }

    [Fact]
    public async Task Another_athletes_sessions_and_records_are_never_offered_nor_counted()
    {
        var squat = await LiftId("back squat");
        var athleteA = await _app.SignedInBrowser(StubUser.Member("offers-athlete-a", "Athlete A"));
        await Force(athleteA, squat, [("1", "105")], "2026-12-03");
        await Exec("DELETE FROM rep_max_records");
        var athleteB = await _app.SignedInBrowser(StubUser.Member("offers-athlete-b", "Athlete B"));

        Assert.Empty((await (await athleteB.Get("/records/offers")).ReadHtml()).QuerySelectorAll("main li.card"));
        Assert.Null((await (await athleteB.Get("/prs")).ReadHtml()).QuerySelector("a[href='/records/offers']"));
        Assert.Single((await (await athleteA.Get("/records/offers")).ReadHtml()).QuerySelectorAll("main li.card"));

        // B's heavier-than-nothing set is B's own first record, never A's.
        await Force(athleteB, squat, [("1", "90")], "2026-12-04");
        Assert.Equal(["90 kg|2026-12-04"], await Records(squat));
    }

    // #873, ADR 0060: a Renfo set of a lift at 1, 3 or 5 reps is recorded as a Force set is; a WOD line never is.
    [Fact]
    public async Task A_Renfo_set_of_a_lift_is_recorded_told_marked_kept_in_step_and_deleted_with_its_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var deadlift = await LiftId("deadlift");

        var saved = await Wod(browser, "accessory", deadlift, "5", "100");

        Assert.Equal(["100 kg|2026-12-03"], await Records(deadlift));
        var list = await (await browser.Get(saved)).ReadHtml();
        Assert.Contains("Deadlift · 5RM", list.QuerySelector(".alert-pr li")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("PR", list.QuerySelector("main .movement-lines .tag-pr")!.TextContent);

        var edit = Html.EditPath(saved);
        var form = await (await browser.Get(edit)).ReadHtml();
        var lowered = await browser.Post(edit, form.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value"),
            ("Version", form.QuerySelector("input[name=Version]")!.GetAttribute("value")!), ("Date", "2026-12-03T10:00"), ("Parts[0].Type", "accessory"),
            ("Parts[0].Movements[0]", deadlift.ToString()), ("Parts[0].Reps[0]", "5"), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "90"));
        Assert.Equal(HttpStatusCode.Redirect, lowered.StatusCode);
        Assert.Equal(["90 kg|2026-12-03"], await Records(deadlift));

        var delete = Html.DeletePath(saved);
        await browser.Post(delete, await browser.AntiforgeryToken(delete));
        Assert.Empty(await Records(deadlift));
    }

    [Theory]
    [InlineData("amrap")]
    [InlineData("for_time")]
    [InlineData("emom")]
    public async Task A_WOD_line_of_a_lift_never_creates_a_record(string type)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var deadlift = await LiftId("deadlift");

        await Wod(browser, type, deadlift, "5", "100");

        Assert.Empty(await Records(deadlift));
    }

    [Fact]
    public async Task Renfo_sets_of_sessions_saved_before_are_found_added_or_ignored()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var deadlift = await LiftId("deadlift");
        var squat = await LiftId("back squat");
        await Wod(browser, "accessory", deadlift, "5", "100", "2026-12-03");
        await Wod(browser, "accessory", squat, "3", "80", "2026-12-04");
        await Exec("DELETE FROM rep_max_records");

        var offers = await (await browser.Get("/records/offers")).ReadHtml();
        Assert.Equal(["Back squat · 3RM", "Deadlift · 5RM"], offers.QuerySelectorAll("main li.card h3").Select(h => h.TextContent));

        var token = await browser.AntiforgeryToken("/records/offers");
        var set = offers.QuerySelectorAll("main li.card form input[name=set]")[0].GetAttribute("value")!;
        await browser.Post("/records/offers?handler=Decline", token, ("set", set));
        Assert.Equal(1, await Scalar("SELECT count(*)::int AS \"Value\" FROM part_movements WHERE pr_declined"));
        Assert.Equal(["Deadlift · 5RM"], (await (await browser.Get("/records/offers")).ReadHtml()).QuerySelectorAll("main li.card h3").Select(h => h.TextContent));

        await browser.Post("/records/offers?handler=AddAll", token);
        Assert.Equal(["100 kg|2026-12-03"], await Records(deadlift));
        Assert.Empty(await Records(squat));
    }

    /// <summary>A Renfo or a WOD part with one set of a lift; the address of the page it lands on.</summary>
    private static async Task<string> Wod(HttpClient browser, string type, Guid lift, string reps, string load, string date = "2026-12-03")
    {
        List<(string, string)> fields = [("Date", date), ("Parts[0].Type", type), ("Parts[0].Movements[0]", lift.ToString()), ("Parts[0].Reps[0]", reps),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", load)];
        switch (type)
        {
            case "amrap":
                fields.AddRange([("Parts[0].DurationMin", "10"), ("Parts[0].Rounds", "5"), ("Parts[0].ExtraReps", "0")]);
                break;
            case "for_time":
                fields.AddRange([("Parts[0].CapMin", "10"), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "8"), ("Parts[0].TimeSec", "0")]);
                break;
            case "emom":
                fields.AddRange([("Parts[0].IntervalSeconds", "60"), ("Parts[0].IntervalCount", "10"), ("Parts[0].TotalReps", "50")]);
                break;
        }

        return (await Save(browser, [.. fields])).Headers.Location!.OriginalString;
    }

    private static async Task Record(HttpClient browser, Guid lift, int reps, string load, string date)
    {
        var response = await browser.Post("/prs/new", await browser.AntiforgeryToken("/prs/new"), ("Lift", lift.ToString()), ("Reps", reps.ToString(CultureInfo.InvariantCulture)), ("Load", load), ("Date", date), ("Note", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    /// <summary>A Force part of one lift, sets as (reps, load); the address of the page it lands on.</summary>
    private static async Task<string> Force(HttpClient browser, Guid lift, (string Reps, string Load)[] sets, string date = "2026-12-03")
    {
        var fields = new List<(string, string)> { ("Date", date), ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "20"), ("Parts[0].Lift", lift.ToString()) };
        for (var i = 0; i < sets.Length; i++)
        {
            fields.Add(($"Parts[0].Sets[{i}].Reps", sets[i].Reps));
            fields.Add(($"Parts[0].Sets[{i}].Load", sets[i].Load));
        }

        return (await Save(browser, [.. fields])).Headers.Location!.OriginalString;
    }

    private static async Task<HttpResponseMessage> Save(HttpClient browser, params (string, string)[] fields)
    {
        var response = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"), fields);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response;
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>The records of a lift as "load|date", heaviest first, whoever owns them.</summary>
    private async Task<List<string>> Records(Guid lift)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Database.SqlQuery<string>(
            $"SELECT concat(trim_scale(load_kg), ' kg|', performed_on) AS \"Value\" FROM rep_max_records WHERE movement_id = {lift} ORDER BY performed_on, load_kg").ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task Exec(string sql)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken);
    }

    private async Task<int> Scalar(string sql)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.SqlQueryRaw<int>(sql).SingleAsync(TestContext.Current.CancellationToken);
    }
}
