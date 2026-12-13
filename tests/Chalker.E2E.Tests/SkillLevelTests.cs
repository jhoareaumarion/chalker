using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #15: the level slider in a real browser.
public sealed class SkillLevelTests(PostgresServer postgres)
{
    private static readonly string[] Views = ["/skills/tree/pulling", "/", "/skills/box-pull-up"];

    [Fact]
    public async Task The_words_follow_the_slider_and_the_level_is_saved_on_a_small_phone()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.GotoAsync("/skills/ring-row");

        // The arrow keys move a native range by one step, as a drag does.
        await page.Locator("#level").PressAsync("ArrowRight");
        await page.Locator("#level").PressAsync("ArrowRight");

        await Assertions.Expect(page.Locator("output[for=level]")).ToHaveTextAsync("En progrès · 3 reps");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.Locator("p.state")).ToContainTextAsync("3/10 reps");
        await phone.AssertNoHorizontalScroll();
        foreach (var path in Views)
        {
            await page.GotoAsync(path);
            await phone.AssertNoHorizontalScroll();
        }
    }
}
