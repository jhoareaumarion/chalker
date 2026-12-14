using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #199: a session is logged without a network, from the page kept on the phone, and sent once it returns.
public sealed class OfflineSessionTests(PostgresServer postgres)
{
    [Fact]
    public async Task A_session_logged_without_a_network_is_listed_then_sent_with_its_new_movement()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await phone.CutNetwork();
        await page.Visit("/sessions/new");
        await Assertions.Expect(page.Locator("#date")).Not.ToHaveValueAsync("");

        await page.GetByRole(AriaRole.Radio, new() { Name = "AMRAP" }).CheckAsync();
        await page.Locator("#p1-dur-min").FillAsync("12");
        await page.Locator("#p1-rounds").FillAsync("5");
        await page.Locator("#p1-mv-open").ClickAsync();
        await page.Locator("#p1-q").FillAsync("Sandbag carry");
        await page.Locator("#p1-new-name").FillAsync("Sandbag carry");
        await page.Locator("#p1-pick [data-act=mv-new]").ClickAsync();
        await Assertions.Expect(page.Locator("#p1-mv .mv-item")).ToHaveCountAsync(1);
        await page.Locator("#notes").FillAsync("Au parc");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();

        await page.WaitForURLAsync("**/sessions");
        var pending = page.Locator("[data-outbox-pending=session] li");
        await Assertions.Expect(pending).ToContainTextAsync("AMRAP");
        await Assertions.Expect(pending).ToContainTextAsync("Non envoyée");
        await phone.AssertNoHorizontalScroll();

        // It opens as it was typed.
        await pending.GetByRole(AriaRole.Link).ClickAsync();
        await Assertions.Expect(page.Locator("#p1-rounds")).ToHaveValueAsync("5");
        await Assertions.Expect(page.Locator("#p1-mv .mv-item")).ToContainTextAsync("Sandbag carry");
        await Assertions.Expect(page.Locator("#notes")).ToHaveValueAsync("Au parc");

        await page.Visit("/sessions");
        // The server's clock stands still in tests, while the phone dated the session with its own.
        phone.App.Time.Advance(TimeSpan.FromMinutes(5));
        await phone.RestoreNetwork();
        await Assertions.Expect(page.Locator("li.session-fold")).ToHaveCountAsync(1, new() { Timeout = 30_000 });
        await page.Locator("li.session-fold > details > summary").ClickAsync();
        await Assertions.Expect(page.Locator("li.session-fold")).ToContainTextAsync("Sandbag carry");
        await Assertions.Expect(page.Locator("li.session-fold")).ToContainTextAsync("Au parc");

        using var scope = phone.App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        Assert.Single(await db.Movements.AsNoTracking().Where(m => m.Name == "Sandbag carry").ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_copy_opened_days_later_is_dated_now_in_the_athletes_zone()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await phone.CutNetwork();
        // 23:30 UTC is already the next day in Paris.
        await page.Clock.SetFixedTimeAsync(new DateTime(2030, 3, 9, 23, 30, 0, DateTimeKind.Utc));

        await page.Visit("/sessions/new");

        await Assertions.Expect(page.Locator("#date")).ToHaveValueAsync("2030-03-10T00:30");
    }

    [Fact]
    public async Task A_form_redrawn_by_the_server_is_still_kept_and_queued()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await phone.WaitForTheCopies();
        await Script.OpenPicker(page);
        await page.Locator("#p1-dur-min").FillAsync("10");
        await page.Locator("#p1-rounds").FillAsync("3");
        await Script.Tick(page, "Burpee");
        await page.Locator("#p1-pick [data-add]").ClickAsync();
        await page.Locator("#p1-mv .line-menu summary").ClickAsync();
        await Script.Swap(page, () => page.Locator("#p1-mv button[value^='mv-edit']").ClickAsync());
        await page.Locator("#notes").FillAsync("Après le tour au serveur");

        await phone.CutNetwork();
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();

        await page.WaitForURLAsync("**/sessions");
        await Assertions.Expect(page.Locator("[data-outbox-pending=session] li")).ToContainTextAsync("AMRAP");
        await phone.RestoreNetwork();
    }

    [Fact]
    public async Task A_session_being_typed_is_still_there_after_the_app_is_closed()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/new");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Libre" }).CheckAsync();
        await page.Locator("#p1-desc").FillAsync("Mobilité");
        await page.Locator("button[data-act=add-part]").ClickAsync();
        await page.Locator("#partie-2").GetByRole(AriaRole.Radio, new() { Name = "AMRAP" }).CheckAsync();
        await page.Locator("#p2-dur-min").FillAsync("8");

        await page.Visit("/sessions");
        await page.Visit("/sessions/new");

        await Assertions.Expect(page.GetByText("Saisie reprise")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#p1-desc")).ToHaveValueAsync("Mobilité");
        await Assertions.Expect(page.Locator("#p2-dur-min")).ToHaveValueAsync("8");
        await Assertions.Expect(page.Locator("#partie-2").GetByRole(AriaRole.Radio, new() { Name = "AMRAP" })).ToBeCheckedAsync();

        await page.Locator("[data-draft-discard]").ClickAsync();
        await Assertions.Expect(page.Locator("section.part")).ToHaveCountAsync(1);
        await Assertions.Expect(page.GetByText("Saisie reprise")).ToHaveCountAsync(0);

        // Saved, a session leaves no draft behind.
        await page.GetByRole(AriaRole.Radio, new() { Name = "Libre" }).CheckAsync();
        await page.Locator("#p1-desc").FillAsync("Course");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions#*");
        await page.Visit("/sessions/new");
        await Assertions.Expect(page.Locator("#p1-desc")).ToHaveValueAsync("");
        await Assertions.Expect(page.GetByText("Saisie reprise")).ToHaveCountAsync(0);
    }
}
