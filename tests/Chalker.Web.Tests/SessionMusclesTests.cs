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
            ["Principaux: Quadriceps, fessiers, lombaires, trapèzes", "Secondaires: Ischio-jambiers, mollets, abdominaux, grand dorsal, pectoraux, épaules, biceps, avant-bras", "En soutien: Triceps"],
            card.QuerySelectorAll(".muscle-levels > div").Select(d => $"{d.QuerySelector("dt")!.TextContent}: {d.QuerySelector("dd")!.TextContent}"));
        Assert.EndsWith("Indicatif, d'après des études d'électromyographie.", card.QuerySelector("p.muted")!.TextContent, StringComparison.Ordinal);
        var map = card.QuerySelector("svg.bodymap")!;
        Assert.Equal("true", map.GetAttribute("aria-hidden"));
        Assert.Equal("3", map.QuerySelector("#session-erector-spinae-right")!.GetAttribute("data-intensity"));
        Assert.Equal("1", map.QuerySelector("#session-triceps-right")!.GetAttribute("data-intensity"));
        Assert.True(card.CompareDocumentPosition(page.QuerySelectorAll("main .part-view")[^1]) == AngleSharp.Dom.DocumentPositions.Preceding);
    }

    [Fact]
    public async Task A_session_of_a_single_lift_shows_that_lifts_levels()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await Log(browser, [("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lift", await Id("back squat")), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "80")]);

        var levels = (await (await browser.Get(detail)).ReadHtml()).QuerySelectorAll("main .muscle-levels dd").Select(d => d.TextContent);

        Assert.Equal(["Quadriceps, fessiers", "Ischio-jambiers, lombaires", "Mollets, abdominaux"], levels);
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
        Assert.Contains("Sandbag carry", page.QuerySelector("main .movement-lines")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_map_is_recalculated_after_an_edit()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var detail = await Log(browser, [("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lift", await Id("back squat")), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "80")]);

        var response = await Log(browser, [("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "10"), ("Parts[0].Description", "x"), ("Parts[0].Rounds", "3"), ("Parts[0].Movements[0]", await Id("pull-up"))], $"{detail}/edit");

        Assert.Equal(detail, response);
        var principal = (await (await browser.Get(detail)).ReadHtml()).QuerySelector("main .muscle-levels dd")!.TextContent;
        Assert.Equal("Grand dorsal, biceps", principal);
    }

    private async Task<(string, string)[]> SampleSession() =>
    [
        ("Parts[0].Type", "strength"), ("Parts[0].ForceCapMin", "10"), ("Parts[0].Lift", await Id("back squat")), ("Parts[0].Sets[0].Reps", "5"), ("Parts[0].Sets[0].Load", "80"),
        ("Parts[1].Type", "emom"), ("Parts[1].IntervalCount", "10"), ("Parts[1].Description", "3 power cleans"), ("Parts[1].Result", "all"), ("Parts[1].Movements[0]", await Id("power clean")),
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
