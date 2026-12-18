using System.Text.RegularExpressions;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #305: « Plus facile » and « Plus dur » in the run of a Renfo, on a small phone.
public sealed class ScaleMovementRunTests(PostgresServer postgres)
{
    private static readonly Regex Session = new("/sessions/[0-9a-f-]{36}$");

    [Fact]
    public async Task A_set_is_scaled_along_its_ladder_and_the_variant_is_told_in_the_recap_and_saved()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await PlanPushUps(phone);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        var easier = page.GetByRole(AriaRole.Button, new() { Name = "Plus facile", Exact = false });
        var harder = page.GetByRole(AriaRole.Button, new() { Name = "Plus dur", Exact = false });
        var back = page.Locator("#run-back");
        var name = page.Locator("#run-name");

        // Push-up is in the middle of its ladder: both buttons, each naming its variant, and no way back yet.
        await Assertions.Expect(name).ToHaveTextAsync("Push-up");
        await Assertions.Expect(easier).ToContainTextAsync("Knee push-up");
        await Assertions.Expect(harder).ToContainTextAsync("Pike push-up");
        await Assertions.Expect(page.Locator("#run-variant")).ToBeHiddenAsync();
        await phone.AssertNoHorizontalScroll();

        // Two taps on « Plus dur » reach the box variant: its place, the box height of the profile, no load stepper.
        await harder.ClickAsync();
        await harder.ClickAsync();
        await Assertions.Expect(name).ToHaveTextAsync("Box pike push-up");
        await Assertions.Expect(page.Locator("#run-position")).ToHaveTextAsync("Variante 4 sur 7");
        await Assertions.Expect(page.Locator("#run-target")).ToHaveTextAsync("60 cm");
        await Assertions.Expect(back).ToContainTextAsync("Revenir à Push-up");
        await Assertions.Expect(page.Locator("#run-sets .run-stepper")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator("#run-sets .run-stepper strong")).ToHaveTextAsync("12");
        await Assertions.Expect(page.Locator("#run-parts button").First).ToHaveClassAsync(new Regex("changed"));
        await Assertions.Expect(page.Locator("#run-parts button").First).ToContainTextAsync("±");
        // « Ensuite » is the rest here, and the next set will show the planned movement.
        await Assertions.Expect(page.Locator("#run-next-name")).ToHaveTextAsync("Repos");
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" }).ClickAsync();

        // A rest has no variants; the second set is the planned movement again, with one tap to scale it and one to come back.
        await Assertions.Expect(page.Locator("#run-scale")).ToBeHiddenAsync();
        var pass = page.GetByRole(AriaRole.Button, new() { Name = "Passer le repos" });
        await pass.ClickAsync();
        await pass.ClickAsync();
        await Assertions.Expect(name).ToHaveTextAsync("Push-up");
        await easier.ClickAsync();
        await Assertions.Expect(name).ToHaveTextAsync("Knee push-up");
        await Assertions.Expect(easier).ToBeHiddenAsync();
        await Assertions.Expect(harder).ToContainTextAsync("Push-up");
        await back.ClickAsync();
        await Assertions.Expect(name).ToHaveTextAsync("Push-up");
        await Assertions.Expect(page.Locator("#run-variant")).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Série terminée" }).ClickAsync();

        // The recap names the variant where it was used, and the planned movement for the other set.
        var tiles = page.Locator("#run-summary .tile");
        await Assertions.Expect(tiles.Locator(".tile-name")).ToHaveTextAsync(["Box pike push-up", "Push-up"]);
        await Assertions.Expect(tiles.Locator(".tile-scheme")).ToHaveTextAsync(["12 · 60 cm", "12"]);
        await Assertions.Expect(tiles.First).ToContainTextAsync("au lieu de Push-up");
        await Assertions.Expect(tiles.Nth(1)).Not.ToContainTextAsync("au lieu de");
        await Assertions.Expect(tiles.First.Locator("svg.lift-picto use")).ToHaveAttributeAsync("href", "#fig-box-pike-push-up");
        await phone.AssertNoHorizontalScroll();
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(Session);
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync("Box pike push-up");
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync("60 cm");
    }

    /// <summary>A plan of a Renfo part done twice: a set of 12 Push-ups, then a rest of a minute.</summary>
    private static async Task PlanPushUps(Phone phone)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
        var pushUp = (await db.Movements.SingleAsync(m => m.NameKey == "push-up", TestContext.Current.CancellationToken)).Id.ToString();
        var rest = (await db.Movements.SingleAsync(m => m.NameKey == "rest", TestContext.Current.CancellationToken)).Id.ToString();
        await RunSessionTests.Post(phone,
        [
            ["Date", RunSessionTests.Soon()], ["Parts[0].Type", "accessory"], ["Parts[0].Times", "2"],
            ["Parts[0].Movements[0]", pushUp], ["Parts[0].Reps[0]", "12"],
            ["Parts[0].Movements[1]", rest], ["Parts[0].Reps[1]", "1:00"],
        ]);
    }
}
