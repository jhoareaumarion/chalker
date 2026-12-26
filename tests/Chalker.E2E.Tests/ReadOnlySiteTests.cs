using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #1139: what the scripts do with an answer that refuses a change because the site is read only.
public sealed class ReadOnlySiteTests(PostgresServer postgres)
{
    [Fact]
    public async Task What_was_typed_before_the_switch_stays_on_screen_and_in_the_outbox()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        phone.ExpectErrors = true;

        // A page left open: refused above the form, which keeps what was typed.
        await page.Visit("/prs/new");
        await page.Locator("#load").FillAsync("100");
        await Switch(phone, switched: true);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer le max" }).ClickAsync();
        await Assertions.Expect(page.Locator("main [data-read-only-refusal]")).ToContainTextAsync("Fais ce changement là-bas.");
        await Assertions.Expect(page.Locator("[data-read-only-bar]")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator("#load")).ToHaveValueAsync("100");
        await phone.AssertNoHorizontalScroll();

        // An entry that waited: refused with what to do, kept, and shown without a way to send it.
        await Switch(phone, switched: false);
        await page.Visit("/prs/new");
        await phone.CutNetwork();
        await page.Locator("#load").FillAsync("105");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer le max" }).ClickAsync();
        await Assertions.Expect(page.Locator("#load")).ToHaveValueAsync("");
        await Switch(phone, switched: true);
        await phone.RestoreNetwork();
        await page.Visit("/outbox");
        var card = page.Locator("[data-outbox-list] > li");
        await Assertions.Expect(card).ToContainTextAsync("Fais ce changement là-bas, puis supprime cette saisie d’ici.", new() { Timeout = 30_000 });
        await Assertions.Expect(card.Locator("[data-outbox-retry]")).ToBeHiddenAsync();
        await card.GetByRole(AriaRole.Link, new() { Name = "Voir" }).ClickAsync();
        await Assertions.Expect(page.Locator("#load")).ToHaveValueAsync("105");
        await Assertions.Expect(page.Locator("main form button[type=submit]:visible")).ToHaveCountAsync(0);

        await using var scope = phone.App.Services.CreateAsyncScope();
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().RepMaxRecords.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken));
    }

    private static async Task Switch(Phone phone, bool switched)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Database
            .ExecuteSqlAsync($"update athletes set switched_at = case when {switched} then now() end, deletion_from = case when {switched} then current_date + 30 end", TestContext.Current.CancellationToken);
    }
}
