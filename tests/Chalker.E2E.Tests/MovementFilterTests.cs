using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #83: the movement picker filters while the athlete types, without a request.
public sealed class MovementFilterTests(PostgresServer postgres)
{
    [Fact]
    public async Task The_list_is_filtered_while_typing_as_the_server_searches()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await Script.OpenPicker(page);
        var requests = 0;
        page.Request += (_, _) => requests++;

        var search = page.Locator("#p1-q");
        var count = page.Locator("#p1-pick [data-count]");
        var shown = page.Locator("#p1-pick li[data-key]:not([hidden])");

        // Case, accents, hyphens and spaces are ignored, as MovementChoices.SearchKey ignores them.
        foreach (var query in new[] { "pull up", "PULL-UP", "Pùll-ùp" })
        {
            await search.FillAsync(query);
            await Assertions.Expect(count).ToHaveTextAsync($"13 mouvements sur 185 contiennent « {query} ».");
            await Assertions.Expect(shown).ToHaveCountAsync(13);
        }

        await page.Locator("input[data-name='Pull-up']").CheckAsync();
        await Assertions.Expect(page.Locator("[data-add-label]")).ToHaveTextAsync("Ajouter la sélection (1)");

        await search.FillAsync("back squat");
        await Assertions.Expect(page.Locator("[data-hidden-ticks]")).ToHaveTextAsync("Dont 1 mouvement coché et masqué par la recherche : Pull-up.");

        await search.PressAsync("Enter");

        await search.FillAsync("zzzz");
        await Assertions.Expect(count).ToHaveTextAsync("Aucun mouvement ne contient « zzzz ».");
        await Assertions.Expect(shown).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("#p1-new-name")).ToHaveValueAsync("Zzzz");

        await page.Locator("#p1-pick [data-clear]").ClickAsync();
        await Assertions.Expect(count).ToHaveTextAsync("185 mouvements en 4 groupes.");
        await Assertions.Expect(page.Locator("#p1-new")).ToBeHiddenAsync();
        await Assertions.Expect(search).ToBeFocusedAsync();
        Assert.Equal(0, requests);
    }
}
