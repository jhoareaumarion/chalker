using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #828, ADR 0057: a weight is chosen on a wheel by tenths, the only one whose values are not whole.
public sealed class BodyWeightWheelTests(PostgresServer postgres)
{
    [Fact]
    public async Task A_weight_chosen_on_the_wheel_is_saved_with_its_decimal()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/profile/weight/new");
        var wheel = page.Locator("[data-wheel=weight]");
        await Assertions.Expect(page.Locator("#weight")).ToBeHiddenAsync();
        await Assertions.Expect(wheel).ToHaveAttributeAsync("aria-valuetext", "70,0 kilos");
        await phone.AssertNoHorizontalScroll();

        await page.Locator("#weight-80").CheckAsync();
        await Assertions.Expect(wheel).ToHaveAttributeAsync("aria-valuetext", "80,0 kilos");
        await wheel.PressAsync("ArrowUp");
        await Assertions.Expect(wheel).ToHaveAttributeAsync("aria-valuetext", "80,1 kilos");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(page.Locator("li.record .record-load")).ToHaveTextAsync("80,1 kg");
    }

    // #836: in the onboarding, only a row that was opened and not taken back gives a value.
    [Fact]
    public async Task In_the_onboarding_opening_a_row_gives_a_value_and_taking_it_back_leaves_it_empty()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/start/profile");
        await page.GetByLabel("Homme").CheckAsync();
        var rows = page.Locator("[data-measure-row]");
        var height = rows.Nth(0).Locator("summary");
        var weight = rows.Nth(1).Locator("summary");

        await height.ClickAsync();
        await Assertions.Expect(height).ToContainTextAsync("170 cm");
        await weight.ClickAsync();
        await Assertions.Expect(weight).ToContainTextAsync("70,0 kg");
        await rows.Nth(1).GetByRole(AriaRole.Button, new() { Name = "Retirer" }).ClickAsync();
        await Assertions.Expect(weight).ToContainTextAsync("Ajouter");
        await page.GetByRole(AriaRole.Button, new() { Name = "Continuer" }).ClickAsync();
        await page.WaitForURLAsync("**/start/skills");

        await page.Visit("/start/profile");
        await Assertions.Expect(height).ToContainTextAsync("170 cm");
        await Assertions.Expect(weight).ToContainTextAsync("Ajouter");
    }
}
