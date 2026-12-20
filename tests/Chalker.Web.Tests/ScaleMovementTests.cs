using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #305: a set of a Renfo scaled up or down along the ladder of its movement, in the run.
public sealed class ScaleMovementTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Paris = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private DateTime LocalNow => TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow(), Paris).DateTime;

    [Fact]
    public async Task The_page_gives_the_ladder_of_a_set_that_has_one_and_the_box_height_of_the_profile()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, _, _) = await Plan(browser);

        var page = await (await browser.Get(run)).ReadHtml();

        var steps = page.QuerySelectorAll("[data-step]").ToList();
        // Push-up, rest, Plank (no ladder), then the second round.
        Assert.Equal("Knee push-up|Push-up|Pike push-up|Box pike push-up|Kipping handstand push-up|Strict handstand push-up|Deficit handstand push-up", steps[0].GetAttribute("data-ladder"));
        Assert.Equal(("1", "3"), (steps[0].GetAttribute("data-rung"), steps[0].GetAttribute("data-ladder-box")));
        Assert.All(steps.Where(s => s.GetAttribute("data-kind") == "rest"), s => Assert.Empty(s.GetAttribute("data-ladder")!));
        Assert.Empty(steps.First(s => s.GetAttribute("data-name") == "Plank").GetAttribute("data-ladder")!);
        Assert.Equal("60", page.QuerySelector("#run")!.GetAttribute("data-box-cm"));
        Assert.Equal("Plus facile", page.QuerySelector("#run-easier strong")!.TextContent.Trim());
        Assert.Equal("Plus dur", page.QuerySelector("#run-harder strong")!.TextContent.Trim());
    }

    [Fact]
    public async Task A_variant_is_saved_on_its_set_with_the_reps_of_the_plan_and_the_default_box_height_and_the_other_sets_keep_the_plan()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Plan(browser);

        // Step 0 is the first Push-up, done as Box pike push-up; step 3 is the second, done as planned.
        var saved = await browser.Post(run, token, ("version", version),
            ("results[0].Step", "0"), ("results[0].Reps", "12"), ("results[0].Movement", "Box pike push-up"),
            ("results[1].Step", "3"), ("results[1].Reps", "12"));

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(["Box pike push-up 12 60 cm", "Push-up 12 "], await Lines());
        var card = (await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml()).QuerySelector("main")!.TextContent;
        Assert.Contains("Box pike push-up", card, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_movement_that_is_not_on_the_ladder_of_the_planned_one_is_ignored()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (run, version, token) = await Plan(browser);

        await browser.Post(run, token, ("version", version),
            ("results[0].Step", "0"), ("results[0].Reps", "12"), ("results[0].Movement", "Pull-up"),
            ("results[1].Step", "3"), ("results[1].Reps", "12"), ("results[1].Movement", "Push-up"));

        // A rung of another ladder, and the planned movement itself, change nothing.
        // Two rounds done alike are one line, done twice (#824).
        Assert.Equal(["Push-up 12 "], await Lines());
    }

    private async Task<List<string>> Lines()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var lines = await db.PartMovements.IgnoreQueryFilters().AsNoTracking().Include(m => m.Movement).Include(m => m.Quantities).ToListAsync(TestContext.Current.CancellationToken);
        return [.. lines.OrderBy(m => m.Position).Where(m => m.Reps is not null)
            .Select(m => $"{m.Movement!.Name} {m.Reps} {string.Join(' ', m.Quantities.Select(q => $"{q.Value.ToString("0.##", CultureInfo.InvariantCulture)} {Chalker.Domain.Quantity.Code(q.Unit)}"))}")];
    }

    /// <summary>A plan of a Renfo part done twice: Push-up, which has a ladder, a rest, a Plank, which has none.</summary>
    private async Task<(string Run, string Version, string Token)> Plan(HttpClient browser)
    {
        string pushUp, plank, rest;
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            pushUp = (await db.Movements.SingleAsync(m => m.NameKey == "push-up", TestContext.Current.CancellationToken)).Id.ToString();
            plank = (await db.Movements.SingleAsync(m => m.NameKey == "plank", TestContext.Current.CancellationToken)).Id.ToString();
            rest = (await db.Movements.SingleAsync(m => m.NameKey == "rest", TestContext.Current.CancellationToken)).Id.ToString();
        }

        var saved = await browser.Post("/sessions/new", await browser.AntiforgeryToken("/sessions/new"),
            ("Date", LocalNow.AddMinutes(1).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)),
            ("Parts[0].Type", "accessory"), ("Parts[0].Times", "2"),
            ("Parts[0].Movements[0]", pushUp), ("Parts[0].Reps[0]", "12"),
            ("Parts[0].Movements[1]", rest), ("Parts[0].Reps[1]", "1:00"),
            ("Parts[0].Movements[2]", plank), ("Parts[0].Qty[2].Line", "2"), ("Parts[0].Qty[2].Unit", "s"), ("Parts[0].Qty[2].Value", "30"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var run = $"/sessions/{Html.SessionId(saved.Headers.Location!.OriginalString)}/run";
        var page = await (await browser.Get(run)).ReadHtml();
        return (run, page.QuerySelector("input[name=version]")!.GetAttribute("value")!, await browser.AntiforgeryToken(run));
    }
}
