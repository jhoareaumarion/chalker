using AngleSharp.Html.Dom;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #429, ADR 0040: a movement an athlete added takes the seed's data once the seed holds its name.
public class SeedCompletesMovementTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_lift_an_athlete_added_shows_its_muscles_once_the_seed_holds_it_and_keeps_its_author()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("author", "Alice Author"));
        var (authorId, id) = await AddedByAthlete("author", "Front squat", isLift: true);
        Assert.Null((await Page(browser, $"/lifts/{id}")).QuerySelector(".lift-anatomy"));

        var result = await ApplySeed();

        Assert.Equal(1, result.Completed);
        Assert.NotNull((await Page(browser, $"/lifts/{id}")).QuerySelector(".lift-anatomy"));
        var movement = await Find(id);
        Assert.Equal(authorId, movement.CreatedByAthleteId);
        Assert.NotNull(movement.CompletedAt);
        Assert.True(movement.IsSeeded);
    }

    [Fact]
    public async Task Applying_the_seed_again_completes_nothing_more()
    {
        await _app.SignedInBrowser(StubUser.Member("author", "Alice Author"));
        var (_, id) = await AddedByAthlete("author", "Front squat", isLift: true);
        await ApplySeed();
        var first = (await Find(id)).CompletedAt;

        var again = await ApplySeed();

        Assert.Equal(0, again.Completed);
        Assert.Equal(0, again.Inserted);
        Assert.Equal(first, (await Find(id)).CompletedAt);
    }

    [Fact]
    public async Task A_movement_added_with_another_lift_flag_than_the_seed_is_left_as_it_is()
    {
        await _app.SignedInBrowser(StubUser.Member("author", "Alice Author"));
        // Thruster is a lift in the seed.
        var (_, id) = await AddedByAthlete("author", "Thruster", isLift: false);

        var result = await ApplySeed();

        Assert.Equal(["Thruster"], result.Mismatched);
        var movement = await Find(id);
        Assert.Null(movement.CompletedAt);
        Assert.False(movement.IsSeeded);
        Assert.False(movement.IsLift);
    }

    [Fact]
    public async Task A_movement_the_seed_does_not_hold_stays_an_athletes_movement()
    {
        await _app.SignedInBrowser(StubUser.Member("author", "Alice Author"));
        var (_, id) = await AddedByAthlete("author", "Sandbag carry", isLift: false, replaceSeeded: false);

        var result = await ApplySeed();

        Assert.Equal(0, result.Completed);
        Assert.Null((await Find(id)).CompletedAt);
    }

    /// <summary>Puts a movement added by the athlete under <paramref name="name"/>, as if it had been added before the seed held that name.</summary>
    private async Task<(Guid Author, Guid Id)> AddedByAthlete(string subject, string name, bool isLift, bool replaceSeeded = true)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var author = await db.Athletes.Where(a => a.Subject == subject).Select(a => a.Id).SingleAsync(Cancel);
        if (replaceSeeded)
        {
            Assert.Equal(1, await db.Movements.Where(m => m.NameKey == Movement.KeyOf(name)).ExecuteDeleteAsync(Cancel));
        }

        var movement = Movement.AddedBy(author, name, isLift, DateTimeOffset.UtcNow);
        db.Movements.Add(movement);
        await db.SaveChangesAsync(Cancel);
        return (author, movement.Id);
    }

    private async Task<SeedResult> ApplySeed()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await MovementSeed.Apply(db, MovementSeed.LoadCatalogue(), DateTimeOffset.UtcNow);
    }

    private async Task<Movement> Find(Guid id)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        return await db.Movements.AsNoTracking().SingleAsync(m => m.Id == id, Cancel);
    }

    private static async Task<IHtmlDocument> Page(HttpClient browser, string path) => await (await browser.Get(path)).ReadHtml();
}
