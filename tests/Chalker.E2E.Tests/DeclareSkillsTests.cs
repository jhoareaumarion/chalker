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

    [GeneratedRegex(@"^Bar muscle-up\s?: Verrouillé")]
    private static partial Regex BarMuscleUp();
}
