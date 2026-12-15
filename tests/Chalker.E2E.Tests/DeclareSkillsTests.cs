using System.Text.RegularExpressions;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #446, ADR 0044: a node of step 1 is a button in a foreignObject; a real tap posts the form without script.
public sealed partial class DeclareSkillsTests(PostgresServer postgres)
{
    [Fact]
    public async Task A_tap_on_a_node_saves_and_the_page_comes_back_at_it_on_a_small_phone()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.SetViewportSizeAsync(320, 640);
        await page.Visit("/start/skills/pulling");
        await phone.AssertNoHorizontalScroll();

        await page.GetByRole(AriaRole.Button, new() { NameRegex = BarMuscleUp() }).ClickAsync();

        await Assertions.Expect(page.Locator("[role=status] .alert-title")).ToHaveTextAsync("Bar muscle-up acquis !");
        Assert.EndsWith("#n-bar-muscle-up", page.Url, StringComparison.Ordinal);
        var node = page.Locator("#n-bar-muscle-up");
        await Assertions.Expect(node).ToHaveAttributeAsync("aria-label", new Regex("^Bar muscle-up : Acquis"));
        await Assertions.Expect(node).ToBeInViewportAsync();
        await phone.AssertNoHorizontalScroll();

        // The focus ring shows on the node reached with the keyboard.
        await node.FocusAsync();
        Assert.NotEqual("none", await node.EvaluateAsync<string>("b => getComputedStyle(b).outlineStyle"));
    }

    // #447: the six tiles wrap in two columns and the error state fits too.
    [Fact]
    public async Task Step_2_has_no_sideways_scroll_on_a_small_phone_with_or_without_an_error()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.SetViewportSizeAsync(320, 640);
        await page.Visit("/start/maxes");
        await phone.AssertNoHorizontalScroll();

        await page.Locator("#front-squat").FillAsync("1OO");
        await page.GetByRole(AriaRole.Button, new() { Name = "Terminer" }).ClickAsync();

        await Assertions.Expect(page.Locator(".error-summary")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#front-squat")).ToHaveValueAsync("1OO");
        await phone.AssertNoHorizontalScroll();
    }

    // #448: the recap's tiles wrap in three columns, with skills and maxes.
    [Fact]
    public async Task The_recap_has_no_sideways_scroll_on_a_small_phone()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.SetViewportSizeAsync(320, 640);
        await page.Visit("/start/skills/pulling");
        await page.GetByRole(AriaRole.Button, new() { NameRegex = BarMuscleUp() }).ClickAsync();
        await Assertions.Expect(page.Locator("[role=status] .alert-title")).ToHaveTextAsync("Bar muscle-up acquis !");
        await page.Visit("/start/maxes");
        await page.Locator("#back-squat").FillAsync("120");
        await page.Locator("#deadlift").FillAsync("150");
        await page.GetByRole(AriaRole.Button, new() { Name = "Terminer" }).ClickAsync();

        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Ton carnet est prêt");
        await Assertions.Expect(page.Locator("#h-maxes")).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();
    }

    [GeneratedRegex(@"^Bar muscle-up\s?: Verrouillé")]
    private static partial Regex BarMuscleUp();
}
