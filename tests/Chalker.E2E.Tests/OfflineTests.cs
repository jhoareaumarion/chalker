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

        // Back on line, the same address answers with the page itself.
        await phone.RestoreNetwork();
        await page.GetByRole(AriaRole.Link, new() { Name = "Réessayer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Séances" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Nothing_personal_is_kept()
    {
        await using var phone = await Phone.Open(postgres, StubUser.Member(name: "Enzo Muzart"));
        await phone.WaitForTheWorker();
        await phone.Page.GotoAsync("/profile");

        var kept = await phone.Page.EvaluateAsync<string[]>(
            """
            async () => {
              const kept = [];
              for (const name of await caches.keys()) {
                const cache = await caches.open(name);
                for (const request of await cache.keys()) {
                  const path = new URL(request.url).pathname;
                  const personal = (await (await cache.match(request)).text()).includes('Muzart');
                  kept.push(personal ? 'PERSONAL ' + path : path);
                }
              }
              return kept;
            }
            """);

        Assert.Contains("/offline", kept);
        Assert.All(kept, path => Assert.True(
            path == "/offline" || path == "/_athlete" || path.StartsWith("/css/", StringComparison.Ordinal) || path.StartsWith("/assets/", StringComparison.Ordinal),
            $"{path} is kept."));
    }

    private static Task<string> Background(IPage page) => page.EvaluateAsync<string>("getComputedStyle(document.body).backgroundColor");
}
