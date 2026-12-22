using System.Net;
using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #98: default box height and bell weights in the profile.
public class ProfileDefaultsTests(PostgresServer postgres) : IAsyncLifetime
{
    private static readonly string[] Keys = ["Box", "Dumbbell", "Kettlebell"];

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_standards_page_offers_the_three_standards_with_60_cm_12_5_kg_and_12_kg_chosen()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/profile/standards")).ReadHtml();

        Assert.Equal("Standards par défaut", page.QuerySelector("h1")!.TextContent);
        Assert.Equal(["50 60 75", "10 12,5 15 17,5 20 22,5", "4 8 12 16 20 24 32"], Keys.Select(k => string.Join(' ', page.QuerySelectorAll($"input[name={k}]").Select(i => i.GetAttribute("value")))));
        Assert.Equal(["60", "12,5", "12"], Keys.Select(k => page.QuerySelector($"input[name={k}][checked]")!.GetAttribute("value")));
    }

    [Fact]
    public async Task The_profile_shows_the_installed_version()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Get("/profile")).ReadHtml();

        Assert.Matches(@"^Version installée : \d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$", page.QuerySelector("#app-version")!.TextContent);
    }

    [Fact]
    public async Task Saved_defaults_are_chosen_on_a_new_quantity_and_are_mine_only()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member("defaults-a", "A"));
        var other = await _app.SignedInBrowser(StubUser.Member("defaults-b", "B"));

        var saved = await browser.Post("/profile/standards", await browser.AntiforgeryToken("/profile"), ("Box", "75"), ("Dumbbell", "22,5"), ("Kettlebell", "24"));

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var profile = await (await browser.Get(saved.Headers.Location!.OriginalString)).ReadHtml();
        Assert.Equal("Standards enregistrés.", profile.QuerySelector("[role=status]")!.TextContent.Trim());
        Assert.Equal(["75", "22,5", "24"], await Chosen(browser));
        Assert.Equal(["60", "12,5", "12"], await Chosen(other));
    }

    [Fact]
    public async Task A_value_off_the_list_is_refused_and_nothing_changes()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await (await browser.Post("/profile/standards", await browser.AntiforgeryToken("/profile"), ("Box", "70"), ("Dumbbell", "22,5"), ("Kettlebell", "24"))).ReadHtml();

        Assert.Equal("Choisis une des valeurs proposées pour chaque standard.", page.QuerySelector("[role=alert]")!.TextContent.Trim());
        Assert.Equal(["60", "12,5", "12"], await Chosen(browser));
    }

    [Fact]
    public async Task Changing_a_default_changes_no_logged_session()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var devil = await Id("devil press");
        var token = await browser.AntiforgeryToken("/sessions/new");
        var detail = (await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "amrap"), ("Parts[0].DurationMin", "12"), ("Parts[0].Rounds", "5"),
            ("Parts[0].Movements[0]", devil), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "12,5"))).Headers.Location!.OriginalString;

        await browser.Post("/profile/standards", await browser.AntiforgeryToken("/profile"), ("Box", "60"), ("Dumbbell", "20"), ("Kettlebell", "12"));

        Assert.Equal("Devil press – 12,5 kg", (await (await browser.Get(detail)).ReadHtml()).QuerySelector("main .movement-lines > li:not(.wod-line)")!.TextContent);
    }

    /// <summary>The value chosen on a new box, dumbbell and kettlebell quantity of the session form.</summary>
    private async Task<string?[]> Chosen(HttpClient browser)
    {
        var (box, devil, swing) = (await Id("box jump over"), await Id("devil press"), await Id("american kettlebell swing"));
        var token = await browser.AntiforgeryToken("/sessions/new");
        var page = await (await browser.Post("/sessions/new", token, ("Date", "2026-12-03"), ("Parts[0].Type", "amrap"),
            ("Parts[0].Movements[0]", box), ("Parts[0].Movements[1]", devil), ("Parts[0].Movements[2]", swing),
            ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "cm"), ("Parts[0].Qty[1].Line", "1"), ("Parts[0].Qty[1].Unit", "kg"), ("Parts[0].Qty[2].Line", "2"), ("Parts[0].Qty[2].Unit", "kg"),
            ("Action", "mv-open-1"))).ReadHtml();
        return [.. Enumerable.Range(1, 3).Select(l => page.QuerySelector($"#p1-mv{l}-q1-value input[checked]")?.GetAttribute("value"))];
    }

    private async Task<string> Id(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements
            .Where(m => m.NameKey == nameKey).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken)).ToString();
    }
}
