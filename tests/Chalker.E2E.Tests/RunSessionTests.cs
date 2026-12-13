using System.Globalization;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #265, ADR 0032: the script of the run, on a small phone.
public sealed class RunSessionTests(PostgresServer postgres)
{
    [Fact]
    public async Task An_athlete_runs_a_plan_skips_a_step_and_finds_it_again_after_closing_the_page()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await Plan(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-name")).ToHaveTextAsync("Libre A");
        await Assertions.Expect(page.Locator("#run-next-name")).ToHaveTextAsync("Fin : Libre A");
        await phone.AssertNoHorizontalScroll();

        await page.GetByRole(AriaRole.Button, new() { Name = "Passer la série" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Passer à : Libre B" }).ClickAsync();
        await page.ReloadAsync();

        await Assertions.Expect(page.Locator("#run-title")).ToHaveTextAsync("Libre B");
        await Assertions.Expect(page.Locator("#run-parts button").First).ToHaveClassAsync("run-part done changed");
        await page.GetByRole(AriaRole.Button, new() { Name = "Série faite" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Voir le récapitulatif" }).ClickAsync();
        await Assertions.Expect(page.Locator("#run-summary")).ToContainTextAsync("Libre A : passée");
        await phone.AssertNoHorizontalScroll();

        // #266: validating saves a done session holding what was done.
        await page.GetByRole(AriaRole.Button, new() { Name = "Valider" }).ClickAsync();
        await Assertions.Expect(page.Locator("li.session-fold")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator("li.session-fold.planned")).ToHaveCountAsync(0);
        await page.Locator("li.session-fold summary").ClickAsync();
        await Assertions.Expect(page.Locator("li.session-fold")).ToContainTextAsync("Retour au calme");
        await Assertions.Expect(page.Locator("li.session-fold")).Not.ToContainTextAsync("Mobilité");
    }

    /// <summary>A plan of two text parts, a minute from now, saved from the ordinary form.</summary>
    private static async Task Plan(IPage page)
    {
        await page.GotoAsync("/sessions/new");
        var soon = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).AddMinutes(2);
        await page.Locator("#date").FillAsync(soon.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture));
        await page.GetByRole(AriaRole.Radio, new() { Name = "Libre" }).CheckAsync();
        await page.Locator("#p1-desc").FillAsync("Mobilité");
        await page.Locator("button[name=Action][value=add]").ClickAsync();
        await page.Locator("#partie-2").GetByRole(AriaRole.Radio, new() { Name = "Libre" }).CheckAsync();
        await page.Locator("#p2-desc").FillAsync("Retour au calme");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer la séance" }).ClickAsync();
        await Assertions.Expect(page.Locator("li.session-fold.planned")).ToHaveCountAsync(1);
        await page.Locator("li.session-fold.planned summary").ClickAsync();
    }
}
