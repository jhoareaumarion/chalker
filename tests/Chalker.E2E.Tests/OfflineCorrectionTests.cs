using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #200: a session is corrected or deleted from the pages kept on the phone, without overwriting what changed elsewhere.
public sealed class OfflineCorrectionTests(PostgresServer postgres)
{
    [Fact]
    public async Task An_offline_correction_of_a_session_changed_meanwhile_shows_both_and_applies_the_chosen_one()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        var id = await NewSession(phone, "Première");
        await phone.CutNetwork();

        // Corrected twice before being sent: one change waits, the latest.
        await Correct(page, id, "Hors ligne");
        await Correct(page, id, "Hors ligne, relue");
        await Assertions.Expect(page.Locator("[data-outbox-pending=session] li")).ToHaveCountAsync(1);

        await ChangeElsewhere(phone, "D'un autre appareil");
        phone.ExpectErrors = true;
        await phone.RestoreNetwork();
        // The copy on screen is replaced by the page from the server once it answers.
        await Assertions.Expect(page.Locator("[data-net=off]")).ToBeHiddenAsync(new() { Timeout = 30_000 });
        await page.Visit("/outbox");

        var card = page.Locator("[data-outbox-list] > li");
        await Assertions.Expect(card).ToContainTextAsync("D'un autre appareil", new() { Timeout = 30_000 });
        Assert.Equal("D'un autre appareil", await Description(phone));
        await phone.AssertNoHorizontalScroll();
        phone.ExpectErrors = false;
        await card.GetByRole(AriaRole.Button, new() { Name = "Garder la mienne" }).ClickAsync();

        await Assertions.Expect(card).ToHaveCountAsync(0, new() { Timeout = 30_000 });
        Assert.Equal("Hors ligne, relue", await Description(phone));
    }

    [Fact]
    public async Task A_correction_of_a_session_deleted_meanwhile_can_make_it_again_and_a_delete_is_sent()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        var id = await NewSession(phone, "Première");
        await phone.CutNetwork();
        await Correct(page, id, "Corrigée");
        using (var scope = phone.App.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Sessions.IgnoreQueryFilters().ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        }

        phone.ExpectErrors = true;
        await phone.RestoreNetwork();
        // The copy on screen is replaced by the page from the server once it answers.
        await Assertions.Expect(page.Locator("[data-net=off]")).ToBeHiddenAsync(new() { Timeout = 30_000 });
        await page.Visit("/outbox");
        var card = page.Locator("[data-outbox-list] > li");
        await Assertions.Expect(card).ToContainTextAsync("Supprimée entre-temps", new() { Timeout = 30_000 });
        await card.GetByRole(AriaRole.Button, new() { Name = "Recréer" }).ClickAsync();
        await Assertions.Expect(card).ToHaveCountAsync(0, new() { Timeout = 30_000 });
        phone.ExpectErrors = false;
        Assert.Equal("Corrigée", await Description(phone));

        // Deleted offline, with the same confirmation as online.
        id = await SessionId(phone);
        await page.Visit("/sessions");
        await WaitForTheCopyOf(page, $"/sessions/{id}/delete");
        await phone.CutNetwork();
        await page.Visit($"/sessions/{id}/delete");
        await page.GetByRole(AriaRole.Button, new() { Name = "Supprimer" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions");
        await Assertions.Expect(page.Locator("[data-outbox-pending=session] li")).ToContainTextAsync("Séance à supprimer");
        await phone.RestoreNetwork();
        // An empty outbox proves the delete was applied: an item leaves it on the server's answer alone. No session on the
        // list does not: the copy reloads before it sends, and a page that is loading shows none either.
        await Assertions.Expect(page.Locator("[data-net=off]")).ToBeHiddenAsync(new() { Timeout = 30_000 });
        await page.Visit("/outbox");
        await Assertions.Expect(page.Locator("[data-outbox-empty]")).ToBeVisibleAsync(new() { Timeout = 30_000 });
        Assert.Null(await Description(phone));
        await page.Visit("/sessions");
        await Assertions.Expect(page.Locator("li.session-fold")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Records_and_skills_are_corrected_and_removed_without_a_network()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await page.Visit("/prs/new");
        await page.Locator("#lift").SelectOptionAsync(new SelectOptionValue { Label = "Bench press" });
        await page.Locator("#load").FillAsync("100");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer le max" }).ClickAsync();
        await page.WaitForURLAsync("**/lifts/**");
        await page.Visit("/skills/ring-row");
        await page.Locator("#level").FillAsync("1");
        await page.Locator("form[data-outbox=skill] button[type=submit]").ClickAsync();
        await page.WaitForURLAsync("**/skills/ring-row?**");

        Guid record;
        using (var scope = phone.App.Services.CreateScope())
        {
            record = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().RepMaxRecords.IgnoreQueryFilters().Select(r => r.Id).SingleAsync(TestContext.Current.CancellationToken);
        }

        await page.Visit("/prs");
        await WaitForTheCopyOf(page, $"/prs/{record}/edit");
        await WaitForTheCopyOf(page, $"/prs/{record}/delete");
        await WaitForTheCopyOf(page, "/skills/ring-row/remove");
        await WaitForTheCopyOf(page, "/lifts");
        await phone.CutNetwork();

        // A tab of « Haltéro » that cannot be brought in place opens its copy (#991).
        await page.Locator("[data-section-tabs] a[href='/lifts']").ClickAsync();
        await Assertions.Expect(page.Locator("body[data-kept] #q")).ToBeVisibleAsync();

        // « Prévoir » opens its sheet, on the copy too (#972); closing it gives the focus back.
        await page.Visit("/prs");
        var plan = page.GetByRole(AriaRole.Link, new() { Name = "Prévoir" });
        await plan.ClickAsync();
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Prévoir" });
        await Assertions.Expect(sheet.Locator("a[href='/prs/session']")).ToBeFocusedAsync();
        await phone.AssertNoHorizontalScroll();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(sheet).ToBeHiddenAsync();
        await Assertions.Expect(plan).ToBeFocusedAsync();
        await plan.ClickAsync();
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Annuler" }).ClickAsync();
        await Assertions.Expect(sheet).ToBeHiddenAsync();
        await plan.ClickAsync();
        // The top of the screen is the backdrop.
        await page.Mouse.ClickAsync(10, 10);
        await Assertions.Expect(sheet).ToBeHiddenAsync();
        await Assertions.Expect(plan).ToBeFocusedAsync();

        await page.Visit($"/prs/{record}/edit");
        await page.Locator("#load").FillAsync("105");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await page.WaitForURLAsync("**/prs");
        // Deleting the record takes the place of the correction not sent.
        await page.Visit($"/prs/{record}/delete");
        await page.GetByRole(AriaRole.Button, new() { Name = "Supprimer" }).ClickAsync();
        await page.WaitForURLAsync("**/prs");
        await Assertions.Expect(page.Locator("[data-outbox-pending=record] li")).ToHaveCountAsync(1);
        await page.Visit("/skills/ring-row/remove");
        await page.GetByRole(AriaRole.Button, new() { Name = "Retirer" }).ClickAsync();
        await page.WaitForURLAsync("**/skills/ring-row");

        await phone.RestoreNetwork();
        await Assertions.Expect(page.Locator("[data-net=off]")).ToBeHiddenAsync(new() { Timeout = 30_000 });
        await page.Visit("/outbox");
        await Assertions.Expect(page.Locator("[data-outbox-empty]")).ToBeVisibleAsync(new() { Timeout = 30_000 });
        using var after = phone.App.Services.CreateScope();
        var db = after.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        Assert.Equal(0, await db.RepMaxRecords.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, await db.SkillAchievements.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_correction_saved_online_is_posted_once()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        var id = await NewSession(phone, "Première", copied: false);
        await page.Visit($"/sessions/{id}/edit");
        await Describe(page, "En ligne");
        var posts = 0;
        page.Request += (_, request) => posts += request.Method == "POST" ? 1 : 0;

        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();

        await page.WaitForURLAsync(Script.SessionPage);
        await page.WaitForTimeoutAsync(500);
        Assert.Equal(1, posts);
        Assert.Equal("En ligne", await Description(phone));
    }

    // #306
    [Fact]
    public async Task A_planned_Renfo_waiting_to_be_sent_is_told_by_its_name()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await page.Visit("/sessions/plan?skill=ring-row");
        // To come: one whose day has come opens on its score, in the steps (#770).
        await page.Locator("[data-results]").ClickAsync();
        await page.Locator("#date").FillAsync(StepsTests.InDays(phone, 2));
        await StepsTests.Continue(page, "OK");
        await page.GetByRole(AriaRole.Button, new() { Name = "Planifier" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        var id = await SessionId(phone);
        await WaitForTheCopyOf(page, $"/sessions/{id}/edit");
        await WaitForTheCopyOf(page, $"/sessions/{id}");
        await phone.CutNetwork();

        await page.Visit($"/sessions/{id}/edit");
        await page.Locator("#notes").FillAsync("Hors ligne");
        await page.Locator("form .actionbar button[type=submit]:visible").ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);

        var waiting = page.Locator("[data-outbox-pending=session] li");
        await Assertions.Expect(waiting).ToContainTextAsync("· Renfo Tirage");
        await Assertions.Expect(waiting).Not.ToContainTextAsync("Renfo +");
    }

    /// <summary>Saves a free-form session, then waits for the pages that edit it to be on the phone.</summary>
    private static async Task<Guid> NewSession(Phone phone, string description, bool copied = true)
    {
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await page.Visit("/sessions/new");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Libre" }).CheckAsync();
        await page.Locator("#p1-desc").FillAsync(description);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        var id = await SessionId(phone);
        if (copied)
        {
            await WaitForTheCopyOf(page, $"/sessions/{id}/edit");
            await WaitForTheCopyOf(page, $"/sessions/{id}/delete");
            await WaitForTheCopyOf(page, $"/sessions/{id}");
        }

        return id;
    }

    private static Task WaitForTheCopyOf(IPage page, string path) =>
        page.EvaluateAsync(
            """
            async (path) => {
              while (!(await caches.match(path, { cacheName: 'chalker-pages' }))) {
                (await navigator.serviceWorker.ready).active.postMessage('keep');
                await new Promise((done) => setTimeout(done, 200));
              }
            }
            """,
            path).WaitAsync(TimeSpan.FromMinutes(3)); // Near the end of about 90 pages copied one after the other.

    private static async Task Correct(IPage page, Guid id, string description)
    {
        await page.Visit($"/sessions/{id}/edit");
        await Describe(page, description);
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
    }

    private static async Task Describe(IPage page, string description)
    {
        await page.Locator("[data-open-part]").ClickAsync();
        await page.Locator("#st-text").FillAsync(description);
        await page.GetByRole(AriaRole.Button, new() { Name = "OK" }).ClickAsync();
    }

    private static async Task ChangeElsewhere(Phone phone, string description)
    {
        using var scope = phone.App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        await db.Database.ExecuteSqlAsync($"update session_parts set description = {description}", TestContext.Current.CancellationToken);
        await db.Database.ExecuteSqlAsync($"update sessions set updated_at = updated_at + interval '1 minute'", TestContext.Current.CancellationToken);
    }

    private static async Task<Guid> SessionId(Phone phone)
    {
        using var scope = phone.App.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Sessions.IgnoreQueryFilters().Select(s => s.Id).SingleAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<string?> Description(Phone phone)
    {
        using var scope = phone.App.Services.CreateScope();
        var session = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Sessions.IgnoreQueryFilters().AsNoTracking().Include(s => s.Parts).SingleOrDefaultAsync(TestContext.Current.CancellationToken);
        return session?.Parts.OfType<FreeFormPart>().Single().Description;
    }
}
