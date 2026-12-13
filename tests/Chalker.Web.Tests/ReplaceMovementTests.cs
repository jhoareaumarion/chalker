using AngleSharp.Html.Dom;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #172: replace the movement of a line, keeping what is configured on it.
public class ReplaceMovementTests(PostgresServer postgres) : IAsyncLifetime
{
    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_edit_button_opens_a_picker_under_the_line_and_keeps_its_sets_in_the_form()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var thruster = await Id("thruster");

        var page = await Post(browser, [.. await TwoSets(), ("Action", "mv-edit-1-1")]);

        Assert.Equal(["mv-up-1-1", "mv-down-1-1", "mv-edit-1-1", "mv-remove-1-1"], page.QuerySelectorAll("#p1-mv > ol > li > .line-menu button").Select(b => b.GetAttribute("value")));
        Assert.Equal("Remplacer Thruster", page.QuerySelector("#p1-mv > ol > li details.mv-fold[open] #p1-pick h3")!.TextContent);
        Assert.Equal(["21", "15"], Reps(page));
        Assert.True(page.QuerySelector($"button[value='mv-swap-1-{thruster}']")!.HasAttribute("disabled"));
        Assert.Null(page.QuerySelector("#p1-pick input[type=checkbox]"));
    }

    [Fact]
    public async Task The_chosen_movement_takes_the_line_with_its_sets_reps_loads_and_warmup()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var clean = await Id("clean");

        var page = await Post(browser, [.. await TwoSets(), ("Parts[0].Replacing", "0"), ("Action", $"mv-swap-1-{clean}")]);

        Assert.Equal(["Clean"], Names(page));
        Assert.Null(page.QuerySelector("#p1-pick"));
        Assert.Equal(["21", "15"], Reps(page));
        Assert.Equal(["43", "60"], Values(page));
        // A hidden field or a ticked box, as warm-up sets are enabled or not.
        Assert.Equal("true", page.QuerySelector("input[name='Parts[0].Qty[0].Warmup']")!.GetAttribute("value"));
    }

    [Fact]
    public async Task A_load_off_the_new_movement_s_standard_list_stays_chosen()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (thruster, swing) = (await Id("thruster"), await Id("russian kettlebell swing"));

        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Movements[0]", thruster), ("Parts[0].Reps[0]", "12"), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "43"), ("Parts[0].Replacing", "0"), ("Action", $"mv-swap-1-{swing}")]);

        Assert.Equal("43", page.QuerySelector("input[type=radio][name='Parts[0].Qty[0].Value'][checked]")!.GetAttribute("value"));
    }

    [Fact]
    public async Task A_line_with_no_value_typed_takes_the_new_movement_s_unit()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (pullUp, thruster) = (await Id("pull-up"), await Id("thruster"));

        var page = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Movements[0]", pullUp), ("Parts[0].Reps[0]", "12"), ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", ""), ("Parts[0].Qty[0].Value", ""), ("Parts[0].Replacing", "0"), ("Action", $"mv-swap-1-{thruster}")]);

        // #173: a barbell load has no selector.
        Assert.Equal("kg", page.QuerySelector("input[type=hidden][name='Parts[0].Qty[0].Unit']")!.GetAttribute("value"));
        Assert.Equal(["12"], Reps(page));
    }

    [Fact]
    public async Task A_rest_has_no_reps_and_leaving_it_gives_the_usual_ones()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());
        var (thruster, rest) = (await Id("thruster"), await Id("rest"));

        var toRest = await Post(browser, [.. await TwoSets(), ("Parts[0].Replacing", "0"), ("Action", $"mv-swap-1-{rest}")]);
        Assert.Equal("", toRest.QuerySelector("input[name='Parts[0].Reps[0]']")!.GetAttribute("value") ?? "");

        var back = await Post(browser, [("Parts[0].Type", "amrap"), ("Parts[0].Movements[0]", rest), ("Parts[0].Reps[0]", "1:00"), ("Parts[0].Replacing", "0"), ("Action", $"mv-swap-1-{thruster}")]);
        Assert.Equal(["10"], Reps(back));
    }

    [Fact]
    public async Task Closing_or_moving_ends_the_replacement_without_changing_the_movement()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        foreach (var action in new[] { "mv-close-1", "mv-up-1-1" })
        {
            var page = await Post(browser, [.. await TwoSets(), ("Parts[0].Replacing", "0"), ("Action", action)]);

            Assert.Null(page.QuerySelector("#p1-pick"));
            Assert.Equal(["Thruster"], Names(page));
            Assert.Equal(["43", "60"], Values(page));
        }
    }

    [Fact]
    public async Task A_missing_movement_created_from_the_picker_takes_the_line()
    {
        var browser = await _app.SignedInBrowser(StubUser.Member());

        var page = await Post(browser, [.. await TwoSets(), ("Parts[0].Replacing", "0"), ("Parts[0].NewName", "Sandbag carry"), ("Action", "mv-new-1")]);

        Assert.Equal(["Sandbag carry"], Names(page));
        Assert.Equal(["21", "15"], Reps(page));
        Assert.Equal(["43", "60"], Values(page));
    }

    // A thruster line of two sets, the first a warm-up.
    private async Task<(string, string)[]> TwoSets() =>
    [
        ("Parts[0].Type", "amrap"), ("Parts[0].Movements[0]", await Id("thruster")), ("Parts[0].Reps[0]", "21"),
        ("Parts[0].Qty[0].Line", "0"), ("Parts[0].Qty[0].Unit", "kg"), ("Parts[0].Qty[0].Value", "43"), ("Parts[0].Qty[0].Warmup", "true"),
        ("Parts[0].MoreSets[0].Line", "0"), ("Parts[0].MoreSets[0].Reps", "15"), ("Parts[0].MoreSets[0].Unit", "kg"), ("Parts[0].MoreSets[0].Value", "60"),
    ];

    private static IEnumerable<string> Names(IHtmlDocument page) => page.QuerySelectorAll("#p1-mv > ol .mv-head .row-title").Select(t => t.TextContent);

    private static IEnumerable<string?> Reps(IHtmlDocument page) => page.QuerySelectorAll("#p1-mv .line-sets input[name$='.Reps'], #p1-mv .line-sets input[name*='.Reps[']").Select(i => i.GetAttribute("value"));

    private static IEnumerable<string?> Values(IHtmlDocument page) => page.QuerySelectorAll("#p1-mv .line-sets input[name$='.Value']").Select(i => i.GetAttribute("value"));

    private static async Task<IHtmlDocument> Post(HttpClient browser, (string, string)[] fields)
    {
        var token = await browser.AntiforgeryToken("/sessions/new");
        return await (await browser.Post("/sessions/new", token, [("Date", "2026-12-03"), .. fields])).ReadHtml();
    }

    private async Task<string> Id(string nameKey)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements.SingleAsync(m => m.NameKey == nameKey)).Id.ToString();
    }
}
