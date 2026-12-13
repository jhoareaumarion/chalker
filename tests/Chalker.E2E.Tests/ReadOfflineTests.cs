using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #193, #194: read sessions, PRs and skills without a network.
public sealed class ReadOfflineTests(PostgresServer postgres)
{
    [Fact]
    public async Task Sessions_PRs_and_skills_open_without_a_network_even_when_never_opened()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await LogASession(page, "5 km de course");
        // The session just logged is a change: the copies are made again, with it.
        await page.GotoAsync("/");
        await phone.WaitForTheCopies();

        await phone.CutNetwork();

        await page.GotoAsync("/sessions");
        await Assertions.Expect(page.GetByText("5 km de course").First).ToBeAttachedAsync();
        var bar = page.Locator("[data-net='off']");
        await Assertions.Expect(bar).ToBeVisibleAsync();
        await Assertions.Expect(bar).ToContainTextAsync("Données du");
        await Assertions.Expect(page.Locator("main a[href='/sessions/new']").First).ToHaveAttributeAsync("aria-disabled", "true");
        await phone.AssertNoHorizontalScroll();

        foreach (var (path, heading) in new[] { ("/", "Enzo"), ("/prs", "PR"), ("/skills/box-pull-up", "Box pull-up"), ("/skills/tree/core", "Skills") })
        {
            await page.GotoAsync(path);
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync(heading);
            await Assertions.Expect(bar).ToBeVisibleAsync();
        }

        // What was not copied says that it needs the network.
        await page.GotoAsync("/profile");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Il faut du réseau" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Coming_back_online_is_said_and_the_page_is_the_server_s_again()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await phone.CutNetwork();
        await page.GotoAsync("/sessions");
        await Assertions.Expect(page.Locator("[data-net='off']")).ToBeVisibleAsync();

        await phone.RestoreNetwork();

        await Assertions.Expect(page.Locator("[data-net='on']")).ToBeVisibleAsync(new() { Timeout = 30_000 });
        await Assertions.Expect(page.Locator("[data-net='off']")).ToBeHiddenAsync();
        Assert.Null(await page.EvaluateAsync<string?>("() => document.body.dataset.kept ?? null"));
    }

    [Fact]
    public async Task Coming_back_online_is_said_on_the_next_page_opened_too()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        // The server alone is out of reach: the browser keeps reporting a network.
        phone.App.Unreachable = true;
        await page.GotoAsync("/sessions");
        await Assertions.Expect(page.Locator("[data-net='off']")).ToBeVisibleAsync();

        // The server answers again and the athlete moves on before the app has noticed.
        phone.App.Unreachable = false;
        await page.Locator(".mainnav a[href='/prs']").ClickAsync();

        await Assertions.Expect(page.Locator("[data-net='on']")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-net='off']")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task No_token_is_copied_to_the_phone()
    {
        await using var phone = await Phone.Open(postgres);
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();

        var holding = await phone.Page.EvaluateAsync<string[]>(
            """
            async () => {
              const found = [];
              const cache = await caches.open('chalker-pages');
              for (const request of await cache.keys()) {
                if ((await (await cache.match(request)).text()).includes('__RequestVerificationToken')) found.push(request.url);
              }
              return found;
            }
            """);

        Assert.Empty(holding);
    }

    private static async Task LogASession(IPage page, string description)
    {
        await page.GotoAsync("/sessions/new");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Libre" }).CheckAsync();
        await page.Locator("#p1-desc").FillAsync(description);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("/sessions/new", StringComparison.Ordinal));
    }
}
