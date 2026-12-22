using System.Text.RegularExpressions;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #991, ADR 0063: the tabs of « Haltéro » change the content in place. What happens offline is in OfflineCorrectionTests.
public sealed class HalteroTabsTests(PostgresServer postgres)
{
    [Fact]
    public async Task A_tab_changes_the_content_without_loading_the_page_and_back_leaves_the_section()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/prs/new");
        await Record(page, "Back squat");
        await page.WaitForURLAsync("**/lifts/**");
        // A second record that the server does not take stays on the phone.
        await page.Visit("/prs/new");
        await phone.Context.RouteAsync("**/prs/new", route => route.Request.Method == "POST" ? route.AbortAsync() : route.ContinueAsync());
        phone.ExpectErrors = true;
        await Record(page, "Deadlift");
        await Assertions.Expect(page.GetByText("Gardé sur ce téléphone.")).ToBeVisibleAsync();
        // Asked once before, so that no tab waits for a page the server has never made.
        await page.Visit("/lifts");
        await page.Visit("/prs/progress");

        await page.Visit("/profile");
        await page.Locator(".mainnav a[href='/prs']").ClickAsync();
        var pending = page.Locator("[data-outbox-pending=record] li");
        await Assertions.Expect(pending).ToHaveCountAsync(1);
        // Gone as soon as a page is loaded.
        await page.EvaluateAsync("() => { window.stillHere = true; }");

        await Tap(page, "Lifts", "/lifts", "Haltéro : Lifts · Chalker");
        await Assertions.Expect(page.Locator("#q")).ToBeVisibleAsync();
        await Tap(page, "Progrès", "/prs/progress", "Haltéro : Progrès · Chalker");
        await Tap(page, "PR", "/prs", "Haltéro · Chalker");

        // The board works as when it is loaded: the record not sent, and the sheet.
        await Assertions.Expect(pending).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Link, new() { Name = "Prévoir" }).ClickAsync();
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Prévoir" });
        await Assertions.Expect(sheet).ToBeVisibleAsync();
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Annuler" }).ClickAsync();
        await Assertions.Expect(sheet).ToBeHiddenAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => window.stillHere === true"));

        await page.GoBackAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/profile$"));
    }

    private static async Task Record(IPage page, string lift)
    {
        await page.Locator("#lift").SelectOptionAsync(new SelectOptionValue { Label = lift });
        await page.Locator("#load").FillAsync("100");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer le max" }).ClickAsync();
    }

    private static async Task Tap(IPage page, string tab, string path, string title)
    {
        var link = page.Locator("[data-section-tabs]").GetByRole(AriaRole.Link, new() { Name = tab, Exact = true });
        await link.ClickAsync();
        await Assertions.Expect(page).ToHaveTitleAsync(title);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{path}$"));
        await Assertions.Expect(link).ToHaveAttributeAsync("aria-current", "page");
        await Assertions.Expect(link).ToBeFocusedAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => window.stillHere === true"), $"« {tab} » loaded the page.");
    }
}
