using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #121: durations and time caps in whole minutes, the load before the score, the score last.
public class MinutesAndScoreLastTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Theory]
    [InlineData("amrap", "dur", "De 1 à 120 min.")]
    [InlineData("for_time", "cap", "De 1 à 120 min. Laisse vide s'il n'y a pas de cap.")]
    [InlineData("strength", "fcap", "De 1 à 120 min.")]
    public async Task A_duration_or_cap_is_one_box_in_minutes(string type, string key, string hint)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", type), ("Parts[1].Type", ""), ("Action", "mv-open-1")]);

        Assert.NotNull(page.QuerySelector($"label[for=p1-{key}-min]"));
        Assert.Null(page.QuerySelector($"#p1-{key}-sec"));
        Assert.Equal(hint, page.QuerySelector($"#p1-{key}-hint")!.TextContent);
    }

    [Fact]
    public async Task The_for_time_result_keeps_minutes_and_seconds()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", "for_time"), ("Parts[1].Type", ""), ("Action", "mv-open-1")]);

        Assert.NotNull(page.QuerySelector("#p1-time-min"));
        Assert.NotNull(page.QuerySelector("#p1-time-sec"));
    }

    [Theory]
    [InlineData("amrap", "0", "#p1-dur-err", "La durée va de 1 à 120 min.")]
    [InlineData("amrap", "121", "#p1-dur-err", "La durée va de 1 à 120 min.")]
    [InlineData("amrap", "1:30", "#p1-dur-err", "La durée s'écrit en minutes entières.")]
    [InlineData("for_time", "121", "#p1-cap-err", "Le time cap va de 1 à 120 min.")]
    public async Task A_duration_or_cap_outside_1_to_120_minutes_is_refused(string type, string minutes, string error, string message)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        (string, string)[] part = type == "amrap"
            ? [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", minutes), ("Parts[0].Description", "x"), ("Parts[0].Rounds", "5")]
            : [("Parts[0].Type", "for_time"), ("Parts[0].CapMin", minutes), ("Parts[0].Description", "x"), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "8")];

        var page = await Post(browser, part);

        Assert.Equal(message, page.QuerySelector(error)!.TextContent);
    }

    [Theory]
    [InlineData("amrap", "#p1-rounds")]
    [InlineData("for_time", "#p1-out-finished")]
    [InlineData("emom", "#p1-res-all")]
    public async Task The_load_comes_before_the_score_which_is_the_last_field_of_the_part(string type, string score)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [("Parts[0].Type", type), ("Parts[1].Type", ""), ("Action", "mv-open-1")]);

        var load = page.QuerySelector("#p1-load")!;
        Assert.True(load.CompareDocumentPosition(page.QuerySelector(score)!).HasFlag(DocumentPositions.Following));
        Assert.True(load.CompareDocumentPosition(page.QuerySelector("#p1-mv")!).HasFlag(DocumentPositions.Preceding));
        // After the load, the part holds only score and result fields (each type's are rendered, CSS shows one).
        var section = page.QuerySelector("#partie-1")!;
        var after = section.QuerySelectorAll("input, select, textarea").Where(e => load.CompareDocumentPosition(e).HasFlag(DocumentPositions.Following)).ToList();
        Assert.NotEmpty(after);
        Assert.All(after, e => Assert.NotNull(e.Closest(".if-amrap, .if-fortime, .if-emom")));
    }

    [Fact]
    public async Task A_duration_or_cap_saved_with_seconds_shows_rounded_down_and_saves_as_whole_minutes()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var squat = await MovementId("back squat");
        var detail = (await Save(browser, [
            ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Description", "x"), ("Parts[0].Rounds", "5"),
            ("Parts[1].Type", "for_time"), ("Parts[1].CapMin", "15"), ("Parts[1].Description", "x"), ("Parts[1].Outcome", "finished"), ("Parts[1].TimeMin", "8"),
            ("Parts[2].Type", "strength"), ("Parts[2].ForceCapMin", "10"), ("Parts[2].Lifts[0]", squat), ("Parts[2].Sets[0].Reps", "5"), ("Parts[2].Sets[0].Load", "80")])).Headers.Location!.OriginalString;
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            // Values saved before #121, with seconds.
            await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database.ExecuteSqlRawAsync(
                "UPDATE session_parts SET duration_seconds = duration_seconds + 30, time_cap_seconds = time_cap_seconds + 45, cap_seconds = cap_seconds + 59",
                TestContext.Current.CancellationToken);
        }

        var edit = await (await browser.Get(Html.EditPath(detail))).ReadHtml();
        Assert.Equal(["12", "15", "10"], DurationIds.Select(id => edit.QuerySelector(id)!.GetAttribute("value")));

        var form = (IHtmlFormElement)edit.QuerySelector("#session-form")!;
        var fields = form.Elements.OfType<IHtmlInputElement>().Where(e => e.Name is { Length: > 0 } and not "__RequestVerificationToken" && (e.Type is not ("radio" or "checkbox") || e.IsChecked)).Select(e => (e.Name!, e.Value))
            .Concat(form.Elements.OfType<IHtmlSelectElement>().Select(e => (e.Name!, e.Value ?? "")))
            .Concat(form.Elements.OfType<IHtmlTextAreaElement>().Select(e => (e.Name!, e.Value))).ToArray();
        var saved = await browser.Post(Html.EditPath(detail), await browser.AntiforgeryToken(Html.EditPath(detail)), fields);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        await using var check = _app.Services.CreateAsyncScope();
        var seconds = await check.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database
            .SqlQueryRaw<int>("SELECT coalesce(duration_seconds, 0) + coalesce(time_cap_seconds, 0) + coalesce(cap_seconds, 0) AS \"Value\" FROM session_parts ORDER BY position")
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal([720, 900, 600], seconds);
    }

    private static readonly string[] DurationIds = ["#p1-dur-min", "#p2-cap-min", "#p3-fcap-min"];

    private static async Task<IHtmlDocument> Post(HttpClient browser, (string, string)[] fields) => await (await Save(browser, fields)).ReadHtml();

    private static async Task<HttpResponseMessage> Save(HttpClient browser, (string, string)[] fields)
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await browser.Post("/sessions/new", token, [("Date", "2026-12-03"), .. fields]);
    }

    private async Task<string> MovementId(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken)).ToString();
    }
}
