using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #28: record a rep-max for a lift.
public class RecordRepMaxTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime);

    [Fact]
    public async Task The_form_offers_the_lifts_1_3_or_5_reps_a_load_today_by_default_and_a_note()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");

        var page = await (await browser.Get($"/prs/new?lift={squat}")).ReadHtml();

        Assert.Equal(22, page.QuerySelectorAll("select#lift option").Length);
        Assert.Equal("Back squat", page.QuerySelector("select#lift option[selected]")!.TextContent);
        Assert.Equal(["1", "3", "5"], page.QuerySelectorAll("input[name=Reps]").Select(i => i.GetAttribute("value")));
        Assert.Equal(["1RM", "3RM", "5RM"], page.QuerySelectorAll("input[name=Reps] + label").Select(l => l.TextContent));
        Assert.NotNull(page.QuerySelector("input#load[inputmode=decimal]"));
        Assert.Equal(Iso(Today), page.QuerySelector("input#date")!.GetAttribute("value"));
        Assert.Equal(Iso(Today), page.QuerySelector("input#date")!.GetAttribute("max"));
        Assert.Equal("300", page.QuerySelector("textarea#note")!.GetAttribute("maxlength"));
    }

    [Fact]
    public async Task Today_is_the_date_in_the_configured_time_zone()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        // 23:30 UTC is already the next day in Paris. The next one, less than a day away, so the session stays valid.
        var now = _app.Time.GetUtcNow();
        var lateEvening = new DateTimeOffset(now.Date, TimeSpan.Zero).AddHours(23).AddMinutes(30);
        _app.Time.SetUtcNow(lateEvening > now ? lateEvening : lateEvening.AddDays(1));
        var parisDay = DateOnly.FromDateTime(_app.Time.GetUtcNow().UtcDateTime).AddDays(1);

        var page = await (await browser.Get("/prs/new")).ReadHtml();

        Assert.Equal(Iso(parisDay), page.QuerySelector("input#date")!.GetAttribute("value"));
        Assert.Equal(HttpStatusCode.Redirect, (await Record(browser, "back squat", 1, "100", parisDay)).StatusCode);
    }

    [Fact]
    public async Task A_refused_form_lists_every_problem_keeps_what_was_typed_and_saves_nothing()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await Record(browser, "back squat", 3, "975", Today.AddDays(1), "Trop lourd");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        Assert.Equal("Le max n'a pas été enregistré : 2 points à corriger", page.QuerySelector(".error-summary .alert-title")!.TextContent);
        Assert.Equal(["#load", "#date"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("true", page.QuerySelector("input#load")!.GetAttribute("aria-invalid"));
        Assert.Equal("975", page.QuerySelector("input#load")!.GetAttribute("value"));
        Assert.Equal("Trop lourd", page.QuerySelector("textarea#note")!.TextContent);
        Assert.Equal("3", page.QuerySelector("input[name=Reps][checked]")!.GetAttribute("value"));
        Assert.Contains("ne peut pas être dans le futur", page.QuerySelector("#date-err")!.TextContent, StringComparison.Ordinal);
        Assert.Equal(0, await Count());
    }

    [Fact]
    public async Task A_movement_that_is_not_a_lift_or_an_unknown_lift_is_refused()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        Guid burpee;
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            var movement = Domain.Movement.Seeded("Burpee", isLift: false, DateTimeOffset.UtcNow);
            db.Movements.Add(movement);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            burpee = movement.Id;
        }

        foreach (var lift in new[] { burpee, Guid.NewGuid() })
        {
            var page = await (await Post(browser, lift.ToString(), 1, "100", Today)).ReadHtml();
            Assert.Equal(["#lift"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        }

        Assert.Equal(0, await Count());
    }

    [Fact]
    public async Task A_first_record_is_announced_as_a_new_PR_without_gain()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Follow(browser, await Record(browser, "back squat", 3, "97,5", Today));

        var alert = page.QuerySelector("[role=status].alert-pr")!;
        Assert.Equal("Nouveau PR !", alert.QuerySelector(".alert-title")!.TextContent);
        Assert.Equal("3RM · 97,5 kg", alert.QuerySelector(".score")!.TextContent);
        Assert.Null(alert.QuerySelector(".gain"));
        Assert.Equal("Back squat", page.QuerySelector("h1")!.TextContent);
    }

    [Fact]
    public async Task A_record_heavier_than_all_mine_names_the_rep_max_the_load_and_the_gain()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 3, "95", Today.AddDays(-30));
        await Record(browser, "back squat", 3, "90", Today.AddDays(-10));

        var page = await Follow(browser, await Record(browser, "back squat", 3, "100", Today.AddDays(-60)));

        var alert = page.QuerySelector("[role=status].alert-pr")!;
        Assert.Equal("3RM · 100 kg", alert.QuerySelector(".score")!.TextContent);
        Assert.StartsWith("+5 kg par rapport à ton ancien PR (95 kg, ", alert.QuerySelector(".gain")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_lighter_record_is_stored_and_I_am_told_the_current_PR()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 5, "87,5", Today.AddDays(-5));

        var page = await Follow(browser, await Record(browser, "back squat", 5, "85", Today, "Fatigue"));

        var alert = page.QuerySelector("[role=status]")!;
        Assert.DoesNotContain("alert-pr", alert.ClassName, StringComparison.Ordinal);
        Assert.Equal("Record enregistré : 5RM à 85 kg", alert.QuerySelector(".alert-title")!.TextContent);
        Assert.StartsWith("Ce n'est pas ton PR actuel, qui reste à 87,5 kg (", alert.QuerySelector(".alert-body > p:last-child")!.TextContent, StringComparison.Ordinal);
        Assert.Equal(2, await Count());
    }

    [Fact]
    public async Task A_backdated_record_that_was_a_PR_on_its_date_is_not_announced_and_is_marked_as_a_past_PR()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 1, "95", Today.AddDays(-300));
        await Record(browser, "back squat", 1, "105", Today.AddDays(-20));

        var page = await Follow(browser, await Record(browser, "back squat", 1, "97,5", Today.AddDays(-200)));

        var alert = page.QuerySelector("[role=status]")!;
        Assert.DoesNotContain("alert-pr", alert.ClassName, StringComparison.Ordinal);
        Assert.StartsWith("Record enregistré : 1RM à 97,5 kg, le ", alert.QuerySelector(".alert-title")!.TextContent, StringComparison.Ordinal);
        var text = alert.QuerySelector(".alert-body > p:last-child")!.TextContent;
        Assert.StartsWith("Ce n'est pas ton PR actuel, qui reste à 105 kg (", text, StringComparison.Ordinal);
        Assert.Contains("C'était ton PR à cette date", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_equal_load_is_stored_and_I_am_told_it_equals_the_current_PR()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 3, "100", Today.AddDays(-5));

        var page = await Follow(browser, await Record(browser, "back squat", 3, "100,00", Today.AddDays(-50)));

        var alert = page.QuerySelector("[role=status]")!;
        Assert.DoesNotContain("alert-pr", alert.ClassName, StringComparison.Ordinal);
        // The current PR is now the earlier of the two: the record just saved.
        var expectedDay = Today.AddDays(-50).ToString("d MMM yyyy", new System.Globalization.CultureInfo("fr-FR"));
        Assert.Equal($"Il égale ton PR actuel, 100 kg ({expectedDay}).", alert.QuerySelector(".alert-body > p:last-child")!.TextContent);
    }

    [Fact]
    public async Task Each_rep_count_is_independent()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        await Record(browser, "back squat", 3, "140", Today);

        var oneRm = await Follow(browser, await Record(browser, "back squat", 1, "100", Today));
        var otherLift = await Follow(browser, await Record(browser, "front squat", 3, "100", Today));

        Assert.NotNull(oneRm.QuerySelector("[role=status].alert-pr"));
        Assert.Null(oneRm.QuerySelector("[role=status] .gain"));
        Assert.NotNull(otherLift.QuerySelector("[role=status].alert-pr"));
    }

    [Fact]
    public async Task My_PRs_ignore_other_athletes_records()
    {
        var athleteA = await _app.SignedInBrowser(StubUser.Member("athlete-a", "A"));
        await Record(athleteA, "back squat", 1, "200", Today);
        var athleteB = await _app.SignedInBrowser(StubUser.Member("athlete-b", "B"));

        var page = await Follow(athleteB, await Record(athleteB, "back squat", 1, "100", Today));

        Assert.NotNull(page.QuerySelector("[role=status].alert-pr"));
        Assert.Null(page.QuerySelector("[role=status] .gain"));
    }

    [Fact]
    public async Task Another_athlete_cannot_read_my_record() =>
        await _app.AssertOnlyTheOwnerCanReach(async athleteA =>
        {
            var saved = (await Record(athleteA, "back squat", 3, "100", Today)).Headers.Location!.OriginalString;
            return new IsolationCase(
                [(HttpMethod.Get, saved)],
                async owner =>
                {
                    var page = await (await owner.Get(saved)).ReadHtml();
                    Assert.Equal("3RM · 100 kg", page.QuerySelector("[role=status] .score")!.TextContent);
                });
        });

    [Fact]
    public async Task A_lift_page_for_an_unknown_lift_or_record_is_not_found()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await LiftId("back squat");

        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get($"/lifts/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.Get($"/lifts/{squat}?saved={Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.Get($"/lifts/{squat}")).StatusCode);
    }

    private async Task<HttpResponseMessage> Record(HttpClient browser, string liftKey, int reps, string load, DateOnly date, string note = "") =>
        await Post(browser, (await LiftId(liftKey)).ToString(), reps, load, date, note);

    private static async Task<HttpResponseMessage> Post(HttpClient browser, string lift, int reps, string load, DateOnly date, string note = "")
    {
        var token = await browser.AntiforgeryToken("/prs/new");
        return await browser.Post("/prs/new", token, ("Lift", lift), ("Reps", reps.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("Load", load), ("Date", Iso(date)), ("Note", note));
    }

    private static async Task<IHtmlDocument> Follow(HttpClient browser, HttpResponseMessage redirect)
    {
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        return await (await browser.Get(redirect.Headers.Location!.OriginalString)).ReadHtml();
    }

    private async Task<Guid> LiftId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    // Outside a request there is no current athlete: count through a context that sees every athlete's rows.
    private async Task<int> Count()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM rep_max_records").SingleAsync(TestContext.Current.CancellationToken);
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
