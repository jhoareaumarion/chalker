using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Chalker.Web.Tests;

// #646, ADR 0049: plan a WOD of my own for a later day with « Libre », then validate it with its score.
public class PlanWodTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Libre = "/sessions/new?plan=1";

    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    private DateOnly Today => DateOnly.FromDateTime(LocalNow);

    private static string Minute(DateTime at) => at.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>An AMRAP with a movement line, a For Time and an EMOM, as the plan form posts them: no score field.</summary>
    private async Task<(string, string)[]> Wods(string date) =>
    [
        ("Date", date),
        ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "14"), ("Parts[0].Movements[0]", await MovementId("burpee")), ("Parts[0].Reps[0]", "10"),
        ("Parts[1].Type", "for_time"), ("Parts[1].CapMin", "12"), ("Parts[1].Description", "21-15-9 thrusters, pull-ups"),
        ("Parts[2].Type", "emom"), ("Parts[2].IntervalSeconds", "60"), ("Parts[2].IntervalCount", "10"), ("Parts[2].Description", "5 burpees"),
    ];

    [Fact]
    public async Task Libre_opens_the_session_form_as_a_plan_for_tomorrow_with_every_type_and_no_score()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get(Libre)).ReadHtml();

        Assert.Equal("Planifier une séance", page.QuerySelector("main h1")!.TextContent.Trim());
        Assert.Equal("Planifier · WOD libre", page.QuerySelector("main .eyebrow")!.TextContent.Trim());
        // #645, ADR 0049: the back arrow goes to « Quel WOD ? », not to the sessions list.
        Assert.Equal("/sessions/plan/wod", page.QuerySelector("main .back-title a")!.GetAttribute("href"));
        var date = page.QuerySelector("input#date")!;
        Assert.Equal((Iso(Today.AddDays(1)) + "T00:00", Minute(LocalNow)), (date.GetAttribute("value"), date.GetAttribute("min")));
        Assert.Equal("Date et heure prévues", page.QuerySelector("label[for=date]")!.TextContent);
        Assert.Equal("À venir. Pour une séance déjà faite, « Faire une séance ».", page.QuerySelector("#date-hint")!.TextContent);
        Assert.Equal(["amrap", "for_time", "emom", "strength", "accessory", "free_form"], page.QuerySelectorAll("#partie-1 .seg-types input").Select(i => i.GetAttribute("value")));
        Assert.Empty(page.QuerySelectorAll("input[name$='.Rounds'], input[name$='.ExtraReps'], input[name$='.Outcome'], input[name$='.TimeMin'], input[name$='.RepsAtCap'], input[name$='.TotalReps'], input[name=Rpe]"));
        Assert.Equal("Le score se saisit une fois la séance passée : en la validant, ou à la fin de « Lancer ».", page.QuerySelector("#partie-1 p.if-amrap#p1-later-amrap")!.TextContent);
        Assert.NotNull(page.QuerySelector("#partie-1 p.if-fortime#p1-later-fortime"));
        Assert.NotNull(page.QuerySelector("#partie-1 p.if-emom#p1-later-emom"));
        Assert.Equal("Planifier", page.QuerySelector(".actionbar button")!.TextContent.Trim());
        // The draft of « Faire une séance » is not taken up into a plan.
        Assert.Equal("", page.QuerySelector("form#session-form")!.GetAttribute("data-draft") ?? "");
    }

    [Fact]
    public async Task A_wod_planned_for_later_is_saved_without_score_and_shown_as_a_plan_until_validated_with_its_score()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken(Libre);
        // A minute ahead, so that its time can come without the sign-in running out.
        var later = Minute(LocalNow.AddMinutes(1));

        var saved = await browser.Post(Libre, token, await Wods(later));

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var card = saved.Headers.Location!.OriginalString;
        var id = Html.SessionId(card);
        Assert.Equal(["amrap  ", "for_time  ", "emom  "], await Scores(id));
        Assert.True(await Planned(id));
        var page = await (await browser.Get($"/sessions/{id}")).ReadHtml();
        Assert.Equal("Planifiée", page.QuerySelector("main .stack-sm .tag")!.TextContent);
        Assert.Null(page.QuerySelector("main .score-hero"));
        Assert.Null(page.QuerySelector("main .lift-anatomy"));

        // Its day has come: « Lancer » runs it (#650), « Valider » asks every score, under the rules of the form.
        _app.Time.Advance(TimeSpan.FromMinutes(2));
        var due = await (await browser.Get($"/sessions/{id}")).ReadHtml();
        Assert.Equal($"/sessions/{id}/run", due.QuerySelector("main .run-chip")!.GetAttribute("href"));
        Assert.Equal(HttpStatusCode.OK, (await browser.Get($"/sessions/{id}/run")).StatusCode);
        var form = await (await browser.Get(Html.EditPath(card))).ReadHtml();
        Assert.Equal("Valider la séance", form.QuerySelector("main h1")!.TextContent.Trim());
        Assert.Equal("", form.QuerySelector("input#p1-rounds")!.GetAttribute("value") ?? "");
        Assert.Equal("", form.QuerySelector("input#p2-time-min")!.GetAttribute("value") ?? "");
        Assert.Equal("", form.QuerySelector("input#p3-totalreps")!.GetAttribute("value") ?? "");

        var refused = await browser.Post(Html.EditPath(card), token, await Wods(later));
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.Equal(["#p1-rounds", "#p2-time-min", "#p3-totalreps"], (await refused.ReadHtml()).QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.True(await Planned(id));

        var validated = await browser.Post(Html.EditPath(card), token,
            [.. await Wods(later), ("Parts[0].Rounds", "5"), ("Parts[0].ExtraReps", "3"), ("Parts[1].Outcome", "finished"), ("Parts[1].TimeMin", "9"), ("Parts[1].TimeSec", "41"), ("Parts[2].TotalReps", "50")]);

        Assert.Equal(HttpStatusCode.Redirect, validated.StatusCode);
        Assert.False(await Planned(id));
        Assert.Equal(["amrap 5 3", "for_time finished 581", "emom  50"], await Scores(id));
        var done = await (await browser.Get($"/sessions/{id}")).ReadHtml();
        Assert.Null(done.QuerySelector("main .stack-sm .tag"));
        Assert.NotNull(done.QuerySelector("main .score-hero"));
        Assert.NotNull(done.QuerySelector("main .lift-anatomy"));
    }

    [Fact]
    public async Task Libre_refuses_a_time_already_past_and_offers_to_log_the_session_instead()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        // Now, to the minute, is already past: the earliest time of the same day, whatever the hour of the run.
        var refused = await browser.Post(Libre, await browser.AntiforgeryToken(Libre), await Wods(Minute(LocalNow)));

        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        var page = await refused.ReadHtml();
        Assert.Equal(["#date"], page.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.StartsWith("Une séance planifiée est à venir. Maintenant : ", page.QuerySelector("#date-err")!.TextContent, StringComparison.Ordinal);
        Assert.EndsWith(LocalNow.ToString("HH:mm", CultureInfo.InvariantCulture) + ".", page.QuerySelector("#date-err")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("Faire une séance", page.QuerySelector(".actionbar a[href='/sessions/choose']")!.TextContent.Trim());
        Assert.Equal("Planifier une séance", page.QuerySelector("main h1")!.TextContent.Trim());
        Assert.Equal(0, await Sessions());
    }

    [Fact]
    public async Task Logging_a_session_dated_later_refuses_a_score_typed_and_plans_it_without()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var token = await browser.AntiforgeryToken("/sessions/new");
        var tomorrow = Iso(Today.AddDays(1)) + "T00:00";

        var form = await (await browser.Get("/sessions/new")).ReadHtml();
        Assert.Equal("Une date ou une heure à venir planifie la séance ; son score se saisit une fois la séance passée.", form.QuerySelector("#date-hint")!.TextContent);

        var refused = await (await browser.Post("/sessions/new", token,
            [.. await Wods(tomorrow), ("Parts[0].Rounds", "6"), ("Parts[1].Outcome", "finished"), ("Parts[1].TimeMin", "9"), ("Parts[2].TotalReps", "50")])).ReadHtml();

        Assert.Equal(["#p1-rounds", "#p2-out-finished", "#p3-totalreps"], refused.QuerySelectorAll(".error-summary a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Le score se saisit une fois la séance passée.", refused.QuerySelector("#p1-rounds-err")!.TextContent);
        Assert.Equal("Le score se saisit une fois la séance passée.", refused.QuerySelector("#p2-out-err")!.TextContent);
        Assert.Equal("Le score se saisit une fois la séance passée.", refused.QuerySelector("#p3-totalreps-err")!.TextContent);
        Assert.Equal(0, await Sessions());

        // The outcome the form always posts and the "Tour incomplet" bar are no score.
        var saved = await browser.Post("/sessions/new", token, [.. await Wods(tomorrow), ("Parts[0].LastRoundState", "partial"), ("Parts[1].Outcome", "finished")]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.True(await Planned(Html.SessionId(saved.Headers.Location!.OriginalString)));
    }

    [Theory]
    [InlineData("rounds = null, extra_reps = null", "amrap", null)]
    [InlineData("rounds = null", "amrap", "ck_session_parts_amrap")]
    [InlineData("extra_reps = null", "amrap", "ck_session_parts_amrap")]
    [InlineData("rounds = 0, extra_reps = 0", "amrap", "ck_session_parts_amrap")]
    [InlineData("rounds = null, extra_reps = null, last_round_reps = '{{1}}'", "amrap", "ck_session_parts_amrap")]
    [InlineData("outcome = null, time_seconds = null", "for_time", null)]
    [InlineData("outcome = null", "for_time", "ck_session_parts_for_time")]
    [InlineData("time_seconds = null", "for_time", "ck_session_parts_for_time")]
    [InlineData("outcome = 'capped'", "for_time", "ck_session_parts_for_time")]
    [InlineData("rounds = 3, extra_reps = 0", "for_time", "ck_session_parts_amrap")]
    [InlineData("outcome = 'finished', time_seconds = 60", "amrap", "ck_session_parts_for_time")]
    public async Task The_database_takes_a_wod_part_without_any_score_but_refuses_an_incomplete_one(string set, string type, string? constraint)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", Iso(Today.AddDays(-1))),
            ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "14"), ("Parts[0].Description", "Cindy"), ("Parts[0].Rounds", "5"), ("Parts[0].ExtraReps", "3"),
            ("Parts[1].Type", "for_time"), ("Parts[1].Description", "Fran"), ("Parts[1].Outcome", "finished"), ("Parts[1].TimeMin", "4"), ("Parts[1].TimeSec", "10"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var sql = $"update session_parts set {set} where type = '{type}'";

        if (constraint is null)
        {
            Assert.Equal(1, await db.Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken));
        }
        else
        {
            var refused = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken));
            Assert.Equal(("23514", constraint), (refused.SqlState, refused.ConstraintName));
        }
    }

    /// <summary>Each part's type and score columns, in order: "amrap rounds extra_reps", "for_time outcome time", "emom  total".</summary>
    private async Task<List<string>> Scores(string id)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.SqlQueryRaw<string>(
            "select type || ' ' || coalesce(rounds::text, outcome, '') || ' ' || coalesce(extra_reps::text, time_seconds::text, total_reps::text, '') as \"Value\""
            + " from session_parts where session_id = {0} order by position", Guid.Parse(id)).ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<bool> Planned(string id)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database
            .SqlQueryRaw<bool>("select is_planned as \"Value\" from sessions where id = {0}", Guid.Parse(id)).SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<int> Sessions()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database
            .SqlQueryRaw<int>("select count(*)::int as \"Value\" from sessions").SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<string> MovementId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken)).ToString();
    }
}
