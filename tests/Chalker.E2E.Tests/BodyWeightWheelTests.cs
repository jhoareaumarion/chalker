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
}
