using System.Net;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Chalker.Web.Tests;

// #25: pick a lift from a ready-made catalogue.
public class LiftCatalogueTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task A_fresh_install_has_the_24_seeded_lifts_and_the_163_seeded_movements()
    {
        var database = await postgres.CreateDatabase();

        Assert.Equal(0, await MigrateCommand.Run(Config(database), NullLogger.Instance));

        await using var db = Open(database);
        var movements = await db.Movements.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal((24, 163), (movements.Count(m => m.IsLift), movements.Count(m => !m.IsLift)));
        Assert.All(movements, m =>
        {
            Assert.Null(m.CreatedByAthleteId);
            Assert.Equal(m.Name.ToLowerInvariant(), m.NameKey);
        });
    }

    [Fact]
    public async Task Redeploying_neither_duplicates_nor_removes_catalogue_entries()
    {
        var database = await postgres.CreateDatabase();
        Assert.Equal(0, await MigrateCommand.Run(Config(database), NullLogger.Instance));
        await using (var db = Open(database))
        {
            // An entry the file does not list (one an athlete added, or one removed from the file) stays.
            db.Movements.Add(Movement.Seeded("Zercher squat", isLift: true, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(0, await MigrateCommand.Run(Config(database), NullLogger.Instance));

        await using var after = Open(database);
        var names = await after.Movements.Select(m => m.Name).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(188, names.Count);
        Assert.Contains("Zercher squat", names);
    }

    [Fact]
    public async Task A_seeded_name_already_present_in_another_case_is_not_inserted_again()
    {
        var database = await postgres.CreateDatabase();
        Assert.Equal(0, await MigrateCommand.Run(Config(database), NullLogger.Instance));
        await using (var db = Open(database))
        {
            var squat = await db.Movements.SingleAsync(m => m.NameKey == "back squat", TestContext.Current.CancellationToken);
            db.Movements.Remove(squat);
            db.Movements.Add(Movement.Seeded("BACK SQUAT", isLift: true, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(0, await MigrateCommand.Run(Config(database), NullLogger.Instance));

        await using var after = Open(database);
        Assert.Equal("BACK SQUAT", await after.Movements.Where(m => m.NameKey == "back squat").Select(m => m.Name).SingleAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_lifts_are_listed_alphabetically_with_their_English_names()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get("/lifts");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadHtml();
        string[] expected =
        [
            "Back squat", "Bench press", "Clean", "Clean and jerk", "Deadlift", "Front squat", "Hang clean",
            "Hang power clean", "Hang power snatch", "Hip thrust", "Muscle clean", "Overhead squat", "Power clean", "Power snatch", "Push jerk", "Push press",
            "Romanian deadlift", "Snatch", "Sots press", "Split jerk", "Squat clean", "Strict press", "Sumo deadlift", "Thruster",
        ];
        Assert.Equal(expected, page.QuerySelectorAll(".list .row-title").Select(e => e.TextContent));
        Assert.Equal("24 lifts", page.QuerySelector("[role=status]")!.TextContent.Trim());
    }

    [Theory]
    [InlineData("clean")]
    [InlineData("CLEAN")]
    [InlineData("  cLeAn ")]
    public async Task Typing_part_of_a_name_filters_the_lifts_whatever_the_case(string query)
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/lifts?q=" + Uri.EscapeDataString(query))).ReadHtml();

        Assert.Equal(
            ["Clean", "Clean and jerk", "Hang clean", "Hang power clean", "Muscle clean", "Power clean", "Squat clean"],
            page.QuerySelectorAll(".list .row-title").Select(e => e.TextContent));
        Assert.StartsWith("7 lifts sur 24 contiennent « " + query.Trim() + " ».", page.QuerySelector("[role=status]")!.TextContent, StringComparison.Ordinal);
        Assert.Equal(query.Trim(), page.QuerySelector("input#q")!.GetAttribute("value"));
    }

    [Fact]
    public async Task A_filter_that_matches_one_lift_uses_the_singular()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/lifts?q=ruster")).ReadHtml();

        Assert.Equal(["Thruster"], page.QuerySelectorAll(".list .row-title").Select(e => e.TextContent));
        Assert.StartsWith("1 lift sur 24 contient", page.QuerySelector("[role=status]")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_filter_that_matches_nothing_says_so_and_shows_the_text_safely()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var response = await browser.Get("/lifts?q=" + Uri.EscapeDataString("<b>zercher%_"));

        var page = await response.ReadHtml();
        Assert.Empty(page.QuerySelectorAll(".list"));
        Assert.Null(page.QuerySelector(".empty b"));
        Assert.Contains("<b>zercher%_", page.QuerySelector(".empty p")!.TextContent, StringComparison.Ordinal);
        Assert.StartsWith("0 lift sur 24.", page.QuerySelector("[role=status]")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_lifts_are_listed()
    {
        // Burpee is a seeded movement that is not a lift (#60).
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/lifts")).ReadHtml();
        Assert.DoesNotContain("Burpee", page.QuerySelectorAll(".list .row-title").Select(e => e.TextContent));
        Assert.Equal("24 lifts", page.QuerySelector("[role=status]")!.TextContent.Trim());
    }

    private IConfiguration Config(string database) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Chalker:Database:Host"] = postgres.Server.Host,
            ["Chalker:Database:Port"] = postgres.Server.Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Chalker:Database:Name"] = database,
            ["Chalker:Database:Username"] = postgres.Server.Username,
            ["Chalker:Database:Password"] = postgres.Server.Password,
        })
        .Build();

    private ChalkerDbContext Open(string database) => new(new DbContextOptionsBuilder<ChalkerDbContext>()
        .UseNpgsql(new Npgsql.NpgsqlConnectionStringBuilder(postgres.Server.ConnectionString) { Database = database }.ConnectionString)
        .Options);
}
