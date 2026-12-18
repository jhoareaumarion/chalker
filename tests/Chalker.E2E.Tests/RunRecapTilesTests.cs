using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #717: the recap of a run shows the movements as the tiles of a session, on the narrowest phone.
public sealed class RunRecapTilesTests(PostgresServer postgres)
{
    [Fact]
    public async Task A_Renfo_with_a_corrected_set_and_a_skipped_set_is_told_by_a_tile_that_follows_the_corrections()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await PlanPresses(phone);
        await page.SetViewportSizeAsync(320, 640);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        var done = page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" });
        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });

        // One rep more on the first set, the second one skipped, the third as planned.
        await page.GetByRole(AriaRole.Button, new() { Name = "Plus de reps" }).ClickAsync();
        await done.ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Passer la série" }).ClickAsync();
        await pass.ClickAsync();
        await pass.ClickAsync();
        await done.ClickAsync();

        var summary = page.Locator("#run-summary");
        var tile = summary.Locator(".tile");
        await Assertions.Expect(page.Locator("#run-end")).ToBeVisibleAsync();
        await Assertions.Expect(tile).ToHaveCountAsync(1);
        await Assertions.Expect(tile.Locator(".tile-name")).ToHaveTextAsync("Devil press");
        await Assertions.Expect(tile.Locator(".tile-scheme")).ToHaveTextAsync("13-12 · 20\u00a0kg");
        await Assertions.Expect(tile.Locator(".tag")).ToHaveTextAsync(["Ajusté", "1 passée"]);
        // The figure is drawn from the page's own symbols, and the text of the old recap is gone.
        await Assertions.Expect(tile.Locator("svg.lift-picto use")).ToHaveAttributeAsync("href", "#fig-devil-press");
        Assert.True(await tile.Locator("svg.lift-picto").EvaluateAsync<bool>("svg => svg.getBoundingClientRect().width > 20"));
        await Assertions.Expect(summary).Not.ToContainTextAsync("Devil press :");
        await phone.AssertNoHorizontalScroll();

        // The part opened again to correct it: it goes back to its last set, which is done with one rep less; the tile follows.
        await summary.Locator("button.run-part-row").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Moins de reps" }).ClickAsync();
        await done.ClickAsync();
        await Assertions.Expect(page.Locator("#run-end")).ToBeVisibleAsync();
        await Assertions.Expect(tile.Locator(".tile-scheme")).ToHaveTextAsync("13-11 · 20\u00a0kg");
        await Assertions.Expect(tile.Locator(".tag")).ToHaveTextAsync(["Ajusté", "1 passée"]);
        await phone.AssertNoHorizontalScroll();
    }

    [Fact]
    public async Task A_lift_has_its_warmup_apart_and_its_equal_sets_together()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await FailedSetRunTests.PlanForce(phone, [("5", "50", true), ("3", "80", false), ("3", "80", false), ("3", "80", false)]);
        await page.SetViewportSizeAsync(320, 640);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        var done = page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" });
        for (var set = 0; set < 3; set++)
        {
            await done.ClickAsync();
        }

        await done.ClickAsync();
        var tiles = page.Locator("#run-summary .tile");
        await Assertions.Expect(page.Locator("#run-end")).ToBeVisibleAsync();
        await Assertions.Expect(tiles.Locator(".tile-name")).ToHaveTextAsync(["Back squat", "Back squat"]);
        await Assertions.Expect(tiles.Locator(".tile-scheme")).ToHaveTextAsync(["5 × 50\u00a0kg", "3 × 3 · 80\u00a0kg"]);
        await Assertions.Expect(tiles.First.Locator(".tag")).ToHaveTextAsync("Éch.");
        await Assertions.Expect(tiles.Nth(1).Locator(".tag")).ToHaveCountAsync(0);
        await phone.AssertNoHorizontalScroll();
    }

    [Fact]
    public async Task A_row_of_tiles_that_does_not_fit_has_the_arrows_of_the_sessions_list_even_when_the_recap_was_hidden_at_load()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await using (var scope = phone.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            var fields = new List<string[]>();
            fields.Add(["Date", RunSessionTests.Soon()]);
            fields.Add(["Parts[0].Type", "accessory"]);
            var keys = new[] { "push-up", "burpee", "wall ball", "devil press" };
            for (var i = 0; i < keys.Length; i++)
            {
                var id = (await db.Movements.SingleAsync(m => m.NameKey == keys[i], TestContext.Current.CancellationToken)).Id.ToString();
                fields.Add([$"Parts[0].Movements[{i}]", id]);
                fields.Add([$"Parts[0].Reps[{i}]", "10"]);
            }

            await RunSessionTests.Post(phone, [.. fields]);
        }

        await page.SetViewportSizeAsync(320, 640);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        for (var set = 0; set < 4; set++)
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" }).ClickAsync();
        }

        var nav = page.Locator("#run-summary .tiles-nav");
        await Assertions.Expect(page.Locator("#run-summary .tile")).ToHaveCountAsync(4);
        var next = nav.GetByRole(AriaRole.Button, new() { Name = "Mouvement suivant" });
        await Assertions.Expect(next).ToBeVisibleAsync();
        var previous = nav.GetByRole(AriaRole.Button, new() { Name = "Mouvement précédent" });
        await Assertions.Expect(previous).ToHaveAttributeAsync("aria-disabled", "true");
        await next.ClickAsync();
        await Assertions.Expect(previous).ToHaveAttributeAsync("aria-disabled", "false");
        await phone.AssertNoHorizontalScroll();
    }

    /// <summary>A plan of a Renfo part done three times: 12 devil presses of 20 kg, then a rest of a minute.</summary>
    private static async Task PlanPresses(Phone phone)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var press = (await db.Movements.SingleAsync(m => m.NameKey == "devil press", TestContext.Current.CancellationToken)).Id.ToString();
        var rest = (await db.Movements.SingleAsync(m => m.NameKey == "rest", TestContext.Current.CancellationToken)).Id.ToString();
        await RunSessionTests.Post(phone,
        [
            ["Date", RunSessionTests.Soon()], ["Parts[0].Type", "accessory"], ["Parts[0].Times", "3"],
            ["Parts[0].Movements[0]", press], ["Parts[0].Reps[0]", "12"], ["Parts[0].Qty[0].Line", "0"], ["Parts[0].Qty[0].Unit", "kg"], ["Parts[0].Qty[0].Value", "20"],
            ["Parts[0].Movements[1]", rest], ["Parts[0].Reps[1]", "1:00"],
        ]);
    }
}
