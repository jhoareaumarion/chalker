using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #554: the reset dialog of the profile turns « Tout effacer » on only for the word shown, and closes deleting nothing.
public sealed class ResetAccountTests(PostgresServer postgres)
{
    [Fact]
    public async Task The_dialog_asks_for_the_word_closes_without_deleting_and_resets_once_confirmed()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await phone.WaitForTheWorker();
        await page.Visit("/profile");
        var open = page.GetByRole(AriaRole.Link, new() { Name = "Réinitialiser mon compte" });
        // A load that fails while the containers of other tests start shows the offline page, which then replaces itself.
        await Assertions.Expect(open).ToBeVisibleAsync(new() { Timeout = 30_000 });
        var dialog = page.Locator("dialog[data-reset-dialog]");
        var word = dialog.GetByLabel("Pour confirmer, tape EFFACER");
        var submit = dialog.GetByRole(AriaRole.Button, new() { Name = "Tout effacer" });

        await open.ClickAsync();
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await Assertions.Expect(word).ToBeFocusedAsync();
        await Assertions.Expect(submit).ToBeDisabledAsync();
        await phone.AssertNoHorizontalScroll();
        await word.FillAsync("efface");
        await Assertions.Expect(submit).ToBeDisabledAsync();
        await word.FillAsync("  effacer ");
        await Assertions.Expect(submit).ToBeEnabledAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Annuler" }).ClickAsync();
        await Assertions.Expect(dialog).ToBeHiddenAsync();
        Assert.EndsWith("/profile", page.Url, StringComparison.Ordinal);

        // Opened again, the field is empty; Escape closes it too.
        await open.ClickAsync();
        await Assertions.Expect(word).ToHaveValueAsync("");
        await Assertions.Expect(submit).ToBeDisabledAsync();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(dialog).ToBeHiddenAsync();
        Assert.Equal(1, await Athletes(phone));

        // The end of the Keycloak session is not played: the browser is sent to where Keycloak would return.
        await phone.Context.RouteAsync($"{phone.App.Url}profile/reset", async route =>
        {
            var answer = await route.FetchAsync(new() { MaxRedirects = 0 });
            var headers = new Dictionary<string, string>(answer.Headers) { ["location"] = "/profile/reset/done" };
            await route.FulfillAsync(new() { Response = answer, Headers = headers });
        });
        await open.ClickAsync();
        await word.FillAsync("EFFACER");
        await submit.ClickAsync();
        await page.WaitForURLAsync("**/profile/reset/done");

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Tu repars de zéro" })).ToBeVisibleAsync();
        Assert.Equal(0, await Athletes(phone));
        Assert.False(await page.EvaluateAsync<bool>("() => caches.has('chalker-pages')"));
    }

    private static async Task<int> Athletes(Phone phone)
    {
        await using var scope = phone.App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Athletes.CountAsync(TestContext.Current.CancellationToken);
    }
}
