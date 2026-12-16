using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #391: the effort of a session is rated from its card, with or without a network.
public sealed class SessionRpeTests(PostgresServer postgres)
{
    [Fact]
    public async Task A_session_is_rated_from_its_card_online_and_offline()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        var today = DateOnly.FromDateTime(phone.App.Time.GetUtcNow().UtcDateTime);
        await Script.Log(page, today, "Run");
        await Script.Log(page, today, "Row");

        // At a card's own address, where saving leads back to the same page.
        await page.Visit("/sessions");
        var first = page.Locator("li.session-fold").First;
        await page.Visit($"/sessions#{await first.GetAttributeAsync("id")}");
        await first.Locator(".rpe-ask > summary").ClickAsync();
        await first.GetByRole(AriaRole.Radio, new() { Name = "8", Exact = true }).CheckAsync();
        await Assertions.Expect(first.Locator(".rpe-say-8")).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();
        await first.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(first.Locator(".score-band .rpe-chip")).ToHaveTextAsync("RPE 8 · Difficile");

        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await phone.CutNetwork();
        await page.Visit("/sessions");
        var second = page.Locator("li.session-fold").Nth(1);
        await second.Locator(".rpe-ask > summary").ClickAsync();
        await second.GetByRole(AriaRole.Radio, new() { Name = "3", Exact = true }).CheckAsync();
        await second.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-outbox-pending=session] li")).ToContainTextAsync("3/10");

        // The waiting rating opens on its own page, kept on the phone, as it was given.
        await page.Locator("[data-outbox-pending=session] li").GetByRole(AriaRole.Link).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Radio, new() { Name = "3", Exact = true })).ToBeCheckedAsync();
        await page.Visit("/sessions");

        await phone.RestoreNetwork();
        await Assertions.Expect(page.Locator("li.session-fold .score-band .rpe-chip")).ToHaveTextAsync(["RPE 8 · Difficile", "RPE 3 · Facile"], new() { Timeout = 30_000 });
    }
}
