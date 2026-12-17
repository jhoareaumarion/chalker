using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Chalker.Web.Tests;

// #615, ADR 0047: a part recorded as an attempt of a benchmark version. No screen creates one yet.
public class BenchmarkAttemptTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);
    private readonly List<AsyncServiceScope> _scopes = [];

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public async ValueTask DisposeAsync()
    {
        foreach (var scope in _scopes)
        {
            await scope.DisposeAsync();
        }

        await _app.DisposeAsync();
    }

    [Fact]
    public void The_application_loads_the_seeded_catalogue()
    {
        var catalogue = _app.Services.GetRequiredService<BenchmarkCatalogue>();

        Assert.Equal(14, catalogue.All.Count);
        Assert.Equal(new BenchmarkLoad(43m, 29m), catalogue.Find("fran")!.Version(BenchmarkLevel.Rx).Lines[0].Load);
    }

    [Fact]
    public async Task A_part_marked_with_a_benchmark_version_is_stored_on_the_session_date_and_deleting_the_session_removes_it()
    {
        var (browser, athlete, detail) = await LogSession();
        var sessionId = Guid.Parse(detail.Split('/')[^1]);
        var fran = _app.Services.GetRequiredService<BenchmarkCatalogue>().Find("fran")!;

        await using (var db = AsAthlete(athlete))
        {
            var session = await db.Sessions.Include(s => s.Parts).SingleAsync(s => s.Id == sessionId, TestContext.Current.CancellationToken);
            session.Parts.Single(p => p is ForTimePart).MarkAttempt(fran, BenchmarkLevel.Rx);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var db = AsAthlete(athlete))
        {
            var attempt = await db.SessionParts.SingleAsync(p => p.BenchmarkKey != null, TestContext.Current.CancellationToken);
            Assert.Equal(("fran", BenchmarkLevel.Rx, sessionId), (attempt.BenchmarkKey, attempt.BenchmarkVersion, attempt.SessionId));
            Assert.Equal(new DateOnly(2026, 12, 3), await db.Sessions.Where(s => s.Id == attempt.SessionId).Select(s => s.PerformedOn).SingleAsync(TestContext.Current.CancellationToken));
            Assert.Equal(["fran rx"], await Stored(db));
        }

        Assert.Equal(HttpStatusCode.OK, (await browser.Get(detail)).StatusCode);

        var deleted = await browser.Post(Html.DeletePath(detail), await browser.AntiforgeryToken(Html.DeletePath(detail)));

        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        await using (var db = AsAthlete(athlete))
        {
            Assert.Empty(await Stored(db));
        }
    }

    [Theory]
    [InlineData("free_form", "fran", "rx")]
    [InlineData("for_time", "fran", null)]
    [InlineData("for_time", null, "rx")]
    [InlineData("for_time", "fran", "intermediate")]
    public async Task The_database_refuses_a_mark_that_is_not_a_key_and_a_version_on_a_scored_part(string type, string? key, string? version)
    {
        var (_, athlete, _) = await LogSession();
        await using var db = AsAthlete(athlete);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
            $"update session_parts set benchmark_key = {key}, benchmark_version = {version} where type = {type}", TestContext.Current.CancellationToken));

        Assert.Equal(("23514", "ck_session_parts_benchmark"), (refused.SqlState, refused.ConstraintName));
    }

    [Theory]
    [InlineData("amrap")]
    [InlineData("emom")]
    public async Task An_amrap_or_an_emom_can_be_marked_too(string type)
    {
        var (_, athlete, _) = await LogSession();
        await using var db = AsAthlete(athlete);

        Assert.Equal(1, await db.Database.ExecuteSqlAsync(
            $"update session_parts set benchmark_key = 'cindy', benchmark_version = 'beginner' where type = {type}", TestContext.Current.CancellationToken));
    }

    /// <summary>A done session with a For Time, an AMRAP, an EMOM and a Free-form part.</summary>
    private async Task<(HttpClient Browser, Guid Athlete, string Detail)> LogSession()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var response = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", "2026-12-03"),
            ("Parts[0].Type", "for_time"), ("Parts[0].CapMin", "12"), ("Parts[0].Description", "21-15-9 thrusters, pull-ups"), ("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "6"), ("Parts[0].TimeSec", "12"),
            ("Parts[1].Type", "amrap"), ("Parts[1].DurationMin", "20"), ("Parts[1].Description", "Cindy"), ("Parts[1].Rounds", "18"), ("Parts[1].ExtraReps", "3"),
            ("Parts[2].Type", "emom"), ("Parts[2].IntervalSeconds", "60"), ("Parts[2].IntervalCount", "30"), ("Parts[2].Description", "Chelsea"), ("Parts[2].TotalReps", "600"),
            ("Parts[3].Type", "free_form"), ("Parts[3].Description", "Stretching"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var athlete = Guid.Parse(Assert.Single((await browser.Get("/profile")).Headers.GetValues("Chalker-Athlete")));
        return (browser, athlete, response.Headers.Location!.OriginalString);
    }

    private ChalkerDbContext AsAthlete(Guid athlete)
    {
        var scope = _app.Services.CreateAsyncScope();
        _scopes.Add(scope);
        return new ChalkerDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<ChalkerDbContext>>(), CurrentAthlete.For(athlete));
    }

    private static Task<List<string>> Stored(ChalkerDbContext db) =>
        db.Database.SqlQueryRaw<string>("select benchmark_key || ' ' || benchmark_version as \"Value\" from session_parts where benchmark_key is not null")
            .ToListAsync(TestContext.Current.CancellationToken);
}
