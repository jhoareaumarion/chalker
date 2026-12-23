using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #903, ADR 0061 section 4: at the end of a run, the athlete asks Chalker to find their Polar workout, on the narrowest
// phone; offline nothing is offered. The search and its answer are the script's: the Web tests cover the server.
public sealed class RunWatchTests(PostgresServer postgres)
{
    [Fact]
    public async Task The_end_of_a_run_searches_the_workout_and_validating_links_the_one_found()
    {
        var wearables = new StubOpenWearables();
        await using var phone = await Phone.Open(postgres, configure: app =>
        {
            app.Settings["Chalker:Wearables:BaseUrl"] = StubOpenWearables.BaseUrl;
            app.Settings["Chalker:Wearables:ApiKey"] = StubOpenWearables.Key;
            app.Wearables = wearables;
        });
        var page = phone.Page;
        var user = Guid.NewGuid();
        await Execute(phone, db => db.Database.ExecuteSqlAsync($"update athletes set wearables_user_id = {user}, polar_connected_at = now()"));
        await Plan(phone);
        await page.SetViewportSizeAsync(320, 640);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" }).ClickAsync();

        var card = page.Locator("#run-watch");
        var search = card.GetByRole(AriaRole.Button, new() { Name = "Chercher ma séance Polar" });
        await Assertions.Expect(search).ToBeVisibleAsync();
        await Assertions.Expect(card).ToContainTextAsync("Synchronise ta montre avec Polar Flow, puis cherche ta séance.");

        // Offline, nothing is offered.
        await page.Context.SetOfflineAsync(true);
        await Assertions.Expect(card).ToBeHiddenAsync();
        await page.Context.SetOfflineAsync(false);
        await Assertions.Expect(search).ToBeVisibleAsync();

        // Not synced yet: « Pas encore là », then the watch syncs, and the retry finds it, ticked.
        await search.ClickAsync();
        var retry = card.GetByRole(AriaRole.Button, new() { Name = "Réessayer" });
        await Assertions.Expect(retry).ToBeFocusedAsync();
        await Assertions.Expect(card).ToContainTextAsync("Pas encore là.");
        wearables.PolarExercise(user, "Xk3aP0", phone.App.Time.GetUtcNow().AddMinutes(-1), minutes: 52, average: 131);
        phone.App.Time.Advance(TimeSpan.FromSeconds(15));
        await retry.ClickAsync();
        var box = card.GetByRole(AriaRole.Checkbox);
        await Assertions.Expect(box).ToBeCheckedAsync();
        await Assertions.Expect(box).ToBeFocusedAsync();
        await Assertions.Expect(card).ToContainTextAsync("Entraînement · moyenne 131 bpm");
        await phone.AssertNoHorizontalScroll();

        await page.GetByRole(AriaRole.Button, new() { Name = "Valider", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator("#effort .effort-watch h3").First).ToHaveTextAsync("Montre");

        // #1027: the page of the session shows one part at a time, without a step in the history.
        var content = page.Locator("#seance-contenu");
        var effort = page.Locator("#effort");
        var tabs = page.GetByRole(AriaRole.Navigation, new() { Name = "Sections de la séance" });
        await Assertions.Expect(content).ToBeVisibleAsync();
        await Assertions.Expect(effort).ToBeHiddenAsync();
        var steps = await page.EvaluateAsync<int>("history.length");
        await tabs.GetByRole(AriaRole.Link, new() { Name = "Effort" }).ClickAsync();
        await Assertions.Expect(effort).ToBeVisibleAsync();
        await Assertions.Expect(content).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("#corps")).ToBeHiddenAsync();
        await Assertions.Expect(tabs.Locator("[aria-current=true]")).ToHaveTextAsync("Effort");
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("#effort$"));
        Assert.Equal(steps, await page.EvaluateAsync<int>("history.length"));
        await phone.AssertNoHorizontalScroll();

        // « Dissocier » comes back on the tab its address names, from the top of the page.
        await effort.GetByRole(AriaRole.Button, new() { Name = "Dissocier" }).ClickAsync();
        await Assertions.Expect(effort.GetByRole(AriaRole.Status)).ToHaveTextAsync("Séance Polar dissociée.");
        await Assertions.Expect(content).ToBeHiddenAsync();
        await page.WaitForLoadStateAsync();
        // Not WaitForFunctionAsync: the Content-Security-Policy refuses it. The script scrolls up just after the load.
        Assert.True(await page.EvaluateAsync<bool>("async () => { for (let i = 0; i < 40 && scrollY !== 0; i++) await new Promise((done) => setTimeout(done, 50)); return scrollY === 0; }"));
        wearables.Dispose();
    }

    /// <summary>A plan of a Renfo part of one set: 12 devil presses of 20 kg.</summary>
    private static async Task Plan(Phone phone)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var press = (await db.Movements.SingleAsync(m => m.NameKey == "devil press", TestContext.Current.CancellationToken)).Id.ToString();
        await RunSessionTests.Post(phone,
        [
            ["Date", RunSessionTests.Soon()], ["Parts[0].Type", "accessory"], ["Parts[0].Times", "1"],
            ["Parts[0].Movements[0]", press], ["Parts[0].Reps[0]", "12"], ["Parts[0].Qty[0].Line", "0"], ["Parts[0].Qty[0].Unit", "kg"], ["Parts[0].Qty[0].Value", "20"],
        ]);
    }

    private static async Task Execute(Phone phone, Func<ChalkerDbContext, Task<int>> command)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        await command(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }
}
