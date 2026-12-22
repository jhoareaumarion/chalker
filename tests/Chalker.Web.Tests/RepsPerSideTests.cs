using System.Globalization;
using System.Net;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #995: in a Renfo, the reps of a movement done one side after the other say « par bras » or « par jambe ».
public sealed class RepsPerSideTests(PostgresServer postgres) : IAsyncLifetime
{
    // One per arm, one per leg, one with neither.
    private static readonly string[] Movements = ["db row", "db bulgarian split squat", "db goblet squat"];

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_page_and_the_card_of_a_renfo_say_the_side_after_the_reps()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", "accessory");

        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal(["12 DB Row par bras – 20 kg", "12 DB Bulgarian split squat par jambe – 20 kg", "12 DB Goblet squat – 20 kg"],
            page.QuerySelectorAll("main .movement-lines .line-body").Select(l => l.TextContent.Replace('\u00a0', ' ').Trim()));
        var tiles = (await (await browser.Get("/sessions")).ReadHtml()).QuerySelectorAll("li.session-fold .tile .tile-scheme");
        Assert.Equal(["12<br>par bras", "12<br>par jambe", "12"], tiles.Select(t => t.InnerHtml));
    }

    // The WOD line stays as the board writes it: the number is usually the total of both sides.
    [Fact]
    public async Task A_wod_says_no_side()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var card = await Save(browser, "2026-12-03T18:30", "for_time");

        var page = await (await browser.Get(card)).ReadHtml();
        Assert.Equal(["12 DB Row – 20 kg", "12 DB Bulgarian split squat – 20 kg", "12 DB Goblet squat – 20 kg"],
            page.QuerySelectorAll("main .movement-lines .line-body").Select(l => l.TextContent.Replace('\u00a0', ' ').Trim()));
    }

    // The list the athlete has without the script, what the script reads of each set, and the line under the steppers.
    [Fact]
    public async Task The_run_of_a_renfo_says_the_side_and_gives_it_to_the_script()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var soon = TimeZoneInfo.ConvertTime(_app.Time.GetUtcNow().AddMinutes(1), TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
        var card = await Save(browser, soon, "accessory");

        var run = await (await browser.Get($"/sessions/{Html.SessionId(card)}/run")).ReadHtml();

        var steps = run.QuerySelectorAll("[data-step]").ToList();
        Assert.Equal(["DB Row · 12 reps par bras · 20 kg", "DB Bulgarian split squat · 12 reps par jambe · 20 kg", "DB Goblet squat · 12 reps · 20 kg"],
            steps.Select(s => s.TextContent.Trim()));
        // Razor writes a data- attribute with no value as empty.
        Assert.Equal(["arm", "leg", ""], steps.Select(s => s.GetAttribute("data-side")));
        var script = run.QuerySelector("#run")!;
        Assert.Equal(("reps par bras", "reps par jambe"), (script.GetAttribute("data-l-reps-arm"), script.GetAttribute("data-l-reps-leg")));
        Assert.Equal("Si un côté en fait moins, note le plus petit nombre.", run.QuerySelector("#run-sides")!.TextContent);
    }

    // The scripts of « WOD libre » and of the correction of a session read the side on the tile of the movement, offline too.
    [Fact]
    public async Task The_steps_give_the_side_with_each_movement()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/sessions/new/steps")).ReadHtml();

        string? SideOf(string name) => page.QuerySelector($"a.pick[data-name='{name}']")!.GetAttribute("data-side");
        Assert.Equal(("par bras", "par jambe", ""), (SideOf("DB Row"), SideOf("DB Bulgarian split squat"), SideOf("DB Goblet squat")));
    }

    private async Task<string> Save(HttpClient browser, string date, string type)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var movements = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements;
        var fields = new List<(string, string)> { ("Date", date), ("Steps", "{}"), ("Parts[0].Type", type), ("Parts[0].Times", "1") };
        if (type == "for_time")
        {
            fields.AddRange([("Parts[0].Outcome", "finished"), ("Parts[0].TimeMin", "8"), ("Parts[0].TimeSec", "0")]);
        }

        foreach (var (i, key) in Movements.Index())
        {
            var id = (await movements.SingleAsync(m => m.NameKey == key, TestContext.Current.CancellationToken)).Id.ToString();
            fields.AddRange([($"Parts[0].Movements[{i}]", id), ($"Parts[0].Reps[{i}]", "12"), ($"Parts[0].Qty[{i}].Line", $"{i}"), ($"Parts[0].Qty[{i}].Unit", "kg"), ($"Parts[0].Qty[{i}].Value", "20")]);
        }

        var saved = await browser.Post("/sessions/new/steps", await browser.AntiforgeryToken("/sessions/new/steps"), [.. fields]);
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        return saved.Headers.Location!.OriginalString;
    }
}
