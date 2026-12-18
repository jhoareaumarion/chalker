using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #677: in Profil, « Homme » or « Femme » is saved as soon as it is chosen and « Enregistrer » is hidden.
public sealed class BenchmarkLoadsSaveTests(PostgresServer postgres)
{
    // The page the save redirects to; the query value is written « True » by the redirect.
    private static bool Saved(IResponse response) => response.Url.EndsWith("/profile?benchmarkLoadsSaved=True", StringComparison.OrdinalIgnoreCase);

    [Fact]
    public async Task Choosing_saves_at_once_without_the_button_and_the_keyboard_can_go_on()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/profile");
        var section = page.Locator("section[aria-labelledby=h-benchmarks]");
        await Assertions.Expect(section.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" })).ToBeHiddenAsync();

        // Each save is a post and a redirect: wait for the page that follows, not for the radio the athlete just
        // changed, which is checked on the old page too. The confirmation alone is the alert: the net bars become
        // [role=status] only when the script has run, which is what made a broad locator flaky.
        var alert = page.Locator(".alert-success[role=status]");
        await page.RunAndWaitForResponseAsync(() => section.GetByLabel("Femme").CheckAsync(), Saved);
        await Assertions.Expect(alert).ToContainTextAsync("Choix enregistré.");
        await Assertions.Expect(section.GetByLabel("Femme")).ToBeCheckedAsync();
        await Assertions.Expect(section.GetByLabel("Femme")).ToBeFocusedAsync();

        // An arrow key changes the choice, which is saved too, and the focus stays on the group.
        await page.RunAndWaitForResponseAsync(() => page.Keyboard.PressAsync("ArrowLeft"), Saved);
        await Assertions.Expect(alert).ToContainTextAsync("Choix enregistré.");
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

        await Assertions.Expect(bare.Locator(".alert-success[role=status]")).ToContainTextAsync("Choix enregistré.");
        await Assertions.Expect(section.GetByLabel("Homme")).ToBeCheckedAsync();
    }
}
