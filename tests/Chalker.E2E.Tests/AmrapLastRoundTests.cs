using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #521: an AMRAP's last round, one tile per movement line; the extra reps follow the tiles and the bar.
public sealed class AmrapLastRoundTests(PostgresServer postgres)
{
    [Fact]
    public async Task The_tiles_follow_the_lines_and_the_extra_reps_follow_the_tiles_and_the_bar()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await Script.OpenPicker(page);
        await page.Locator("#p1-dur-min").FillAsync("20");
        await page.Locator("#p1-rounds").FillAsync("5");
        var typed = page.Locator("#p1-reps");
        await Assertions.Expect(typed).ToBeVisibleAsync();
        foreach (var name in new[] { "Run", "Pull-up", "Burpee" })
        {
            await Script.Tick(page, name);
        }

        await page.Locator("#p1-pick [data-add]").ClickAsync();
        var tiles = page.Locator("#partie-1 [data-tiles] > li");
        var extra = page.Locator("#p1-extra");

        // Every line has its tile, out of what it counts in its unit, as the lines change.
        await Assertions.Expect(tiles.Locator(".tile-name")).ToHaveTextAsync(["Run", "Pull-up", "Burpee"]);
        await page.Locator("#p1-mv1-q1-value").FillAsync("400");
        await page.Locator("#p1-mv3-reps").FillAsync("8");
        await Assertions.Expect(tiles.Locator(".tile-entry .unit")).ToHaveTextAsync(["/ 400 m", "/ 10", "/ 8"]);
        await Assertions.Expect(tiles.Nth(0)).ToBeVisibleAsync();
        await Assertions.Expect(typed).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("#p1-lr-partial")).ToBeCheckedAsync();

        // #679: the tiles of the last round are swiped sideways by touch, as three of them do not fit.
        Assert.True(await Touch.SwipeRowLeft(await Touch.Start(page), page.Locator("#partie-1 [data-tiles]")));
        await page.Locator("#p1-lr1").ScrollIntoViewIfNeededAsync();

        await page.Locator("#p1-lr1").FillAsync("400");
        await page.Locator("#p1-lr2").FillAsync("10");
        await page.Locator("#p1-lr3").FillAsync("3");
        await Assertions.Expect(extra).ToHaveTextAsync("413");

        // A moved line takes its tile with it, and a removed one takes it away.
        var lines = page.Locator("#p1-mv .mv-item");
        await lines.Nth(2).Locator(".line-menu summary").ClickAsync();
        await lines.Nth(2).Locator("button[data-act=mv-up]").ClickAsync();
        await Assertions.Expect(tiles.Locator(".tile-name")).ToHaveTextAsync(["Run", "Burpee", "Pull-up"]);
        await Assertions.Expect(page.Locator("#p1-lr2")).ToHaveValueAsync("3");
        await Assertions.Expect(page.Locator("#p1-lr2")).ToHaveAttributeAsync("name", "Parts[0].LastRound[1]");
        await lines.Nth(0).Locator(".line-menu summary").ClickAsync();
        await lines.Nth(0).Locator("button[data-act=mv-remove]").ClickAsync();
        await Assertions.Expect(tiles.Locator(".tile-name")).ToHaveTextAsync(["Burpee", "Pull-up"]);
        await Assertions.Expect(extra).ToHaveTextAsync("13");

        // "Tour complet" hides the tiles and counts them 0; they come back as they were.
        await page.Locator("#p1-lr-full").CheckAsync();
        await Assertions.Expect(page.Locator("#partie-1 .last-round .tiles-nav")).ToBeHiddenAsync();
        await Assertions.Expect(extra).ToHaveTextAsync("0");
        await page.Locator("#p1-lr-partial").CheckAsync();
        await Assertions.Expect(page.Locator("#p1-lr1")).ToHaveValueAsync("3");
        await Assertions.Expect(extra).ToHaveTextAsync("13");

        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await Assertions.Expect(page.Locator(".score-hero .num").First).ToHaveTextAsync("5t + 13");

        // Without the script, the bar hides the tiles all the same, and the server counts after the submit.
        var edit = await page.Locator("a[href$='/edit']").First.GetAttributeAsync("href");
        var bare = await phone.PageWithoutScript();
        await bare.Visit(edit!);
        await Assertions.Expect(bare.Locator("#p1-extra")).ToHaveTextAsync("13");
        await bare.Locator("#p1-lr-full").CheckAsync();
        await Assertions.Expect(bare.Locator("#partie-1 .last-round .tiles-nav")).ToBeHiddenAsync();
        await bare.Locator("#p1-lr-partial").CheckAsync();
        await Assertions.Expect(bare.Locator("#p1-lr2")).ToBeVisibleAsync();
        await bare.Locator("#p1-lr2").FillAsync("7");
        await bare.GetByRole(AriaRole.Button, new() { Name = "Enregistrer les modifications" }).ClickAsync();
        await Assertions.Expect(bare.Locator(".score-hero .num").First).ToHaveTextAsync("5t + 10");
        await bare.Context.CloseAsync();
    }

    // #559: a line added in the form has its movement's figure on its tile at once, not the neutral one.
    [Fact]
    public async Task A_line_added_in_the_browser_shows_its_figure_on_its_tile()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await Script.OpenPicker(page);
        await Script.Tick(page, "Wall ball");
        await page.Locator("#p1-pick [data-add]").ClickAsync();

        await Assertions.Expect(page.Locator("#partie-1 [data-tiles] > li .tile-name")).ToHaveTextAsync(["Wall ball"]);
        await Assertions.Expect(page.Locator("#partie-1 [data-tiles] > li use")).ToHaveAttributeAsync("href", "#fig-wall-ball");
    }
}
