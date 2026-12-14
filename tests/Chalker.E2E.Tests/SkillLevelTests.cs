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
        await page.Visit("/skills/ring-row");

        // The arrow keys move a native range by one step, as a drag does.
        await page.Locator("#level").PressAsync("ArrowRight");
        await page.Locator("#level").PressAsync("ArrowRight");

        await Assertions.Expect(page.Locator("output[for=level]")).ToHaveTextAsync("En progrès · 3 reps");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.Locator("p.state")).ToContainTextAsync("3/10 reps");
        await phone.AssertNoHorizontalScroll();
        foreach (var path in Views)
        {
            await page.Visit(path);
            await phone.AssertNoHorizontalScroll();
        }

        // #296: with a started skill, the title and its buttons still share a line.
        await page.SetViewportSizeAsync(384, 800);
        await page.Visit("/");
        var title = (await page.Locator("#h-skills").BoundingBoxAsync())!;
        foreach (var button in await page.Locator("[aria-labelledby=h-skills] .title-row .btn").AllAsync())
        {
            var box = (await button.BoundingBoxAsync())!;
            Assert.True(
                box.X >= title.X + title.Width && box.Y < title.Y + title.Height,
                $"A button is under the title: title {title.X}+{title.Width} at {title.Y}, button {box.X}+{box.Width} at {box.Y}.");
        }
    }

    // #368
    [Fact]
    public async Task With_two_families_ticked_the_others_of_a_renfo_cannot_be_ticked()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/skills/renfo");
        var families = page.Locator("input[name=family]");
        var third = families.Nth(2);

        await families.Nth(0).Locator("xpath=..").ClickAsync();
        await Assertions.Expect(third).ToBeEnabledAsync();
        await families.Nth(1).Locator("xpath=..").ClickAsync();
        await Assertions.Expect(third).ToBeDisabledAsync();
        await Assertions.Expect(families.Nth(0)).ToBeEnabledAsync();

        await families.Nth(1).Locator("xpath=..").ClickAsync();
        await Assertions.Expect(third).ToBeEnabledAsync();

        // Ticked already when the page opens.
        var keys = await families.EvaluateAllAsync<string[]>("boxes => boxes.map(box => box.value)");
        await page.Visit($"/skills/renfo?family={keys[0]}&family={keys[1]}&family={keys[2]}");
        await Assertions.Expect(families.Nth(3)).ToBeDisabledAsync();
        await Assertions.Expect(third).ToBeEnabledAsync();
    }

    [Fact]
    public async Task The_renfo_shows_achieved_skills_on_request_only()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/skills/ring-row");
        await page.Locator("#level").PressAsync("End");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.Locator("p.state")).ToContainTextAsync("Acquis");

        await page.Visit("/skills/renfo?family=pulling&step=skills");
        var achieved = page.Locator("li.is-achieved");
        var heading = page.GetByText("Déjà acquis");
        await Assertions.Expect(achieved).ToBeHiddenAsync();
        await Assertions.Expect(heading).ToBeHiddenAsync();

        await page.GetByLabel("Afficher aussi les skills acquis").CheckAsync();
        await Assertions.Expect(achieved).ToBeVisibleAsync();
        await Assertions.Expect(heading).ToBeVisibleAsync();
        await achieved.Locator("label").ClickAsync();

        // Picked, it stays in sight: it is sent with the form.
        await page.GetByLabel("Afficher aussi les skills acquis").UncheckAsync();
        await Assertions.Expect(achieved).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();
    }
}
