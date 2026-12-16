using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #520: an EMOM's result follows the sum of its sets until another one is typed, and a result that differs says so.
public sealed class EmomSumTests(PostgresServer postgres)
{
    [Fact]
    public async Task The_result_follows_the_sum_of_the_sets_and_a_different_one_shows_the_note()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/new");
        await page.GetByRole(AriaRole.Radio, new() { Name = "EMOM" }).CheckAsync();
        await page.Locator("#p1-count").FillAsync("10");
        await page.Locator("#p1-mv-open").ClickAsync();
        await Script.Tick(page, "Row erg");
        await Script.Tick(page, "Burpee");
        await page.Locator("#p1-pick [data-add]").ClickAsync();
        var result = page.Locator("#p1-totalreps");
        var note = page.Locator("#p1-totalreps-info");

        // Calories and reps are added into one number.
        await page.Locator("#p1-mv1-q1-value").FillAsync("14");
        await page.Locator("#p1-mv2-reps").FillAsync("11");
        await Assertions.Expect(result).ToHaveValueAsync("25");
        await page.Locator("#p1-mv .mv-item").Nth(1).Locator("button[data-act=mv-addset]").ClickAsync();
        await page.Locator("#p1-mv2-s2-reps").FillAsync("10");
        await Assertions.Expect(result).ToHaveValueAsync("35");
        await Assertions.Expect(note).ToBeHiddenAsync();

        // A result typed otherwise stays, and the note says what the movements give, while they differ.
        await result.FillAsync("40");
        await Assertions.Expect(note).ToBeVisibleAsync();
        await Assertions.Expect(note).ToHaveTextAsync("Ce score n'a pas l'air de correspondre à la somme des mouvements (35 reps). Tu peux l'enregistrer quand même.");
        await Assertions.Expect(result).ToHaveAttributeAsync("aria-describedby", "p1-totalreps-info");
        await page.Locator("#p1-mv2-s2-reps").FillAsync("9");
        await Assertions.Expect(result).ToHaveValueAsync("40");
        await Assertions.Expect(note).ToContainTextAsync("(34 reps)");

        // A part done twice doubles the sum; once the result is the sum again, it follows it.
        await page.Locator("#partie-1 button[data-act=more]").ClickAsync();
        await Assertions.Expect(note).ToContainTextAsync("(68 reps)");
        await result.FillAsync("68");
        await Assertions.Expect(note).ToBeHiddenAsync();
        await Assertions.Expect(result).Not.ToHaveAttributeAsync("aria-describedby", "p1-totalreps-info");
        await page.Locator("#partie-1 button[data-act=less]").ClickAsync();
        await Assertions.Expect(result).ToHaveValueAsync("34");

        // A result that differs does not stop saving.
        await result.FillAsync("50");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await Assertions.Expect(page.Locator(".score-hero .num").First).ToHaveTextAsync("50 reps");
    }
}
