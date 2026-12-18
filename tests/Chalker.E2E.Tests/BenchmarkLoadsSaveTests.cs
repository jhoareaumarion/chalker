using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #677: in Profil, « Homme » or « Femme » is saved as soon as it is chosen and « Enregistrer » is hidden.
public sealed class BenchmarkLoadsSaveTests(PostgresServer postgres)
{
    [Fact]
    public async Task Choosing_saves_at_once_without_the_button_and_the_keyboard_can_go_on()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/profile");
        var section = page.Locator("section[aria-labelledby=h-benchmarks]");
        await Assertions.Expect(section.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" })).ToBeHiddenAsync();

        await section.GetByLabel("Femme").CheckAsync();

        await Assertions.Expect(page.Locator("[role=status]")).ToContainTextAsync("Choix enregistré.");
        await Assertions.Expect(section.GetByLabel("Femme")).ToBeCheckedAsync();
        await Assertions.Expect(section.GetByLabel("Femme")).ToBeFocusedAsync();

        // An arrow key changes the choice, which is saved too, and the focus stays on the group.
        await page.Keyboard.PressAsync("ArrowLeft");
        await Assertions.Expect(section.GetByLabel("Homme")).ToBeCheckedAsync();
        await Assertions.Expect(section.GetByLabel("Homme")).ToBeFocusedAsync();

        await page.Visit("/profile");
        await Assertions.Expect(section.GetByLabel("Homme")).ToBeCheckedAsync();
    }

    [Fact]
    public async Task Without_the_script_the_button_stays_and_saves()
    {
        await using var phone = await Phone.Open(postgres);
        var bare = await phone.PageWithoutScript();
        await bare.GotoAsync("/profile");
        var section = bare.Locator("section[aria-labelledby=h-benchmarks]");

        await section.GetByLabel("Homme").CheckAsync();
        await section.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(bare.Locator("[role=status]")).ToContainTextAsync("Choix enregistré.");
        await Assertions.Expect(section.GetByLabel("Homme")).ToBeCheckedAsync();
    }
}
