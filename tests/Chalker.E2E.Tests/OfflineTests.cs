using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #191: open Chalker without a network.
public sealed class OfflineTests(PostgresServer postgres)
{
    [Fact]
    public async Task After_one_visit_Chalker_opens_without_a_network_with_its_styles()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        var background = await Background(page);

        await phone.CutNetwork();
        await page.GotoAsync("/sessions");

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Il faut du réseau" })).ToBeVisibleAsync();
        Assert.Equal(background, await Background(page));
        Assert.True(await page.EvaluateAsync<bool>("document.fonts.load('700 1em \"Barlow Condensed\"').then((fonts) => fonts.length > 0)"));
        Assert.Equal("/sessions", new Uri(page.Url).AbsolutePath);
        await phone.AssertNoHorizontalScroll();

        // Back on line, the page at that address takes the place by itself.
        await phone.RestoreNetwork();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Séances" })).ToBeVisibleAsync(new() { Timeout = 30_000 });
    }

    private static Task<string> Background(IPage page) => page.EvaluateAsync<string>("getComputedStyle(document.body).backgroundColor");
}
