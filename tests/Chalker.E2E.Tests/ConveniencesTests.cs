using System.Text.RegularExpressions;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// The smaller things the first-party script does in a form or a page.
public sealed class ConveniencesTests(PostgresServer postgres)
{
    [Fact]
    public async Task A_form_reacts_before_it_is_sent()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/new");

        // #33: the total duration of an EMOM.
        await page.GetByRole(AriaRole.Radio, new() { Name = "EMOM" }).CheckAsync();
        await page.Locator("#p1-len").FillAsync("90");
        await page.Locator("#p1-count").FillAsync("7");
        await Assertions.Expect(page.Locator("#p1-total")).ToHaveTextAsync("10:30");

        // #32: "Cap atteint" needs a time cap.
        await page.GetByRole(AriaRole.Radio, new() { Name = "For Time" }).CheckAsync();
        await Assertions.Expect(page.Locator("#p1-out-capped")).ToBeDisabledAsync();
        await page.Locator("#p1-cap-min").FillAsync("12");
        await Assertions.Expect(page.Locator("#p1-out-capped")).ToBeEnabledAsync();

        // The menu of a movement line closes on Escape.
        await page.Locator("#p1-mv-open").ClickAsync();
        await Script.Tick(page, "Burpee");
        await page.Locator("#p1-pick [data-add]").ClickAsync();
        var menu = page.Locator(".line-menu");
        await menu.Locator("summary").ClickAsync();
        await Assertions.Expect(menu).ToHaveAttributeAsync("open", "");
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(menu).Not.ToHaveAttributeAsync("open", "");
    }

    [Fact]
    public async Task The_skillsets_of_the_tree_are_stepped_through_on_a_phone()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/skills/tree/pulling");
        var picker = page.Locator("[data-family-picker]");
        var next = picker.Locator("[data-step='1']");

        await Assertions.Expect(picker.Locator(".picker-dots i.is-shown")).ToHaveCountAsync(3);
        await next.ClickAsync();

        await Assertions.Expect(picker.Locator("[data-step='-1']")).ToHaveAttributeAsync("aria-disabled", "false");
        await Assertions.Expect(picker.Locator(".picker-row")).ToHaveClassAsync(new Regex("\\bmore-before\\b"));
    }

    [Fact]
    public async Task The_skillset_tiles_of_the_home_page_are_stepped_through_on_a_phone()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/");
        var previous = page.GetByRole(AriaRole.Button, new() { Name = "Skillset précédent" });
        var next = page.GetByRole(AriaRole.Button, new() { Name = "Skillset suivant" });
        var tiles = page.Locator(".family-tile");

        await Assertions.Expect(previous).ToHaveAttributeAsync("aria-disabled", "true");

        // Beside the tiles, never over them.
        var tile = (await tiles.First.BoundingBoxAsync())!;
        var left = (await previous.BoundingBoxAsync())!;
        var right = (await next.BoundingBoxAsync())!;
        Assert.True(left.X + left.Width <= tile.X);
        Assert.True(tile.X + tile.Width <= right.X);

        await next.ClickAsync();

        // One tile per press: the second one snaps where the first was.
        await Assertions.Expect(previous).ToHaveAttributeAsync("aria-disabled", "false");
        await Assertions.Expect(tiles.Nth(1)).ToBeInViewportAsync(new() { Ratio = 1 });
        await Assertions.Expect(tiles.Nth(0)).Not.ToBeInViewportAsync(new() { Ratio = 0.5f });
        Assert.Equal("/", new Uri(page.Url).AbsolutePath);

        // At the end, the arrow is dimmed.
        var count = await tiles.CountAsync();
        for (var i = 2; i < count; i++)
        {
            await next.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(tiles.Nth(i)).ToBeInViewportAsync(new() { Ratio = 1 });
        }

        await Assertions.Expect(next).ToHaveAttributeAsync("aria-disabled", "true");

        // Three columns: nothing to step through.
        await page.SetViewportSizeAsync(1000, 740);
        await Assertions.Expect(previous).ToBeHiddenAsync();
        await Assertions.Expect(next).ToBeHiddenAsync();
    }

    [Fact]
    public async Task A_bug_report_carries_the_device_and_the_page_seen_before()
    {
        // The page exists only with a token; nothing is sent here.
        await using var phone = await Phone.Open(postgres, configure: app => app.Settings["Chalker:BugReport:Token"] = "test-token");
        var page = phone.Page;
        await page.Visit("/prs");
        await page.Visit("/bug-report");

        await Assertions.Expect(page.Locator("input[name=From]")).ToHaveValueAsync("/prs");
        await Assertions.Expect(page.Locator("input[name=Device]")).ToHaveValueAsync(new Regex("viewport 360x740, browser tab"));
    }
}
