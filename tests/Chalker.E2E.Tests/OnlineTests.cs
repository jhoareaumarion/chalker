using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

public sealed class OnlineTests(PostgresServer postgres)
{
    [Fact]
    public async Task An_athlete_logs_a_session_on_a_small_phone()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.AssertNoHorizontalScroll();

        await page.GotoAsync("/sessions/new");
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Radio, new() { Name = "Libre" }).CheckAsync();
        await page.Locator("#p1-desc").FillAsync("5 km de course");
        await page.GetByLabel("Notes").FillAsync("Première séance au navigateur");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/sessions(?!/new)"));
        await phone.AssertNoHorizontalScroll();
    }

    [Fact]
    public async Task A_cut_network_reaches_the_browser_and_comes_back()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;

        await phone.CutNetwork();
        Assert.False(await page.EvaluateAsync<bool>("navigator.onLine"));
        await Assert.ThrowsAsync<PlaywrightException>(() => page.GotoAsync("/sessions"));

        await phone.RestoreNetwork();
        var response = await page.GotoAsync("/sessions");
        Assert.True(response!.Ok);
    }
}
