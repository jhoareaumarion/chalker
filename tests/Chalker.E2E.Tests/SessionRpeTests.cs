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

        // The chip of the card opens the rating on its own page; saving leads to the page of the session (#558).
        await page.Visit("/sessions");
        await page.Locator("li.session-fold").First.Locator("a.rpe-ask-chip").ClickAsync();
        await page.GetByRole(AriaRole.Radio, new() { Name = "8", Exact = true }).CheckAsync();
        await Assertions.Expect(page.Locator(".rpe-say-8")).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/sessions/[0-9a-f-]{36}$"));
        await page.GetByRole(AriaRole.Link, new() { Name = "Effort", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator("main #effort .effort-rpe")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("main #effort .effort-rpe")).ToHaveTextAsync("RPE 8 Difficile");

        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await phone.CutNetwork();
        await page.Visit("/sessions");
        await page.Locator("li.session-fold").Nth(1).Locator("a.rpe-ask-chip").ClickAsync();
        await page.GetByRole(AriaRole.Radio, new() { Name = "3", Exact = true }).CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        // Back on the page of the session, which shows the rating as not sent.
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/sessions/[0-9a-f-]{36}$"));
        await Assertions.Expect(page.Locator("[data-outbox-pending=session] li")).ToContainTextAsync("3/10");
        // #1027: the tabs work on the kept copy too, and back to « Contenu ».
        await page.GetByRole(AriaRole.Link, new() { Name = "Effort", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-outbox-pending=session] li")).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Contenu", Exact = true }).ClickAsync();

        // The waiting rating opens on its own page, kept on the phone, as it was given.
        await page.Locator("[data-outbox-pending=session] li").GetByRole(AriaRole.Link).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Radio, new() { Name = "3", Exact = true })).ToBeCheckedAsync();
        await page.Visit("/sessions");

        await phone.RestoreNetwork();
        await Assertions.Expect(page.Locator("li.session-fold .score-band .rpe-chip")).ToHaveTextAsync(["RPE 8 · Difficile", "RPE 3 · Facile"], new() { Timeout = 30_000 });
    }
}
