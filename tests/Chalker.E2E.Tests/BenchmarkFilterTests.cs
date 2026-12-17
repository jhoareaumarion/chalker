using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #601: the catalogue of benchmarks is filtered as soon as a character is typed, with no button and no request.
public sealed class BenchmarkFilterTests(PostgresServer postgres)
{
    [Fact]
    public async Task The_list_is_filtered_while_typing_as_the_server_filters()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/benchmarks");
        var requests = 0;
        page.Request += (_, _) => requests++;
        var search = page.Locator("#q");
        var shown = page.Locator("li[data-search]:not([hidden])");
        var status = page.Locator("[data-filter-status]");

        await Assertions.Expect(shown).ToHaveCountAsync(14);
        await Assertions.Expect(status).ToBeHiddenAsync();

        // Case, accents, hyphens and spaces are ignored, as the server ignores them.
        foreach (var query in new[] { "thruster", "THRUSTÈR" })
        {
            await search.FillAsync(query);
            await Assertions.Expect(shown).ToHaveCountAsync(2);
            await Assertions.Expect(status).ToContainTextAsync($"2 benchmarks sur 14 contiennent « {query} ».");
        }

        await search.FillAsync("pull up");
        await Assertions.Expect(shown).ToHaveCountAsync(6);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "EMOM" })).ToBeVisibleAsync();

        await search.FillAsync("isabel");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "EMOM" })).ToBeHiddenAsync();
        await Assertions.Expect(status).ToContainTextAsync("1 benchmark sur 14 contient « isabel ».");

        await search.PressAsync("Enter");
        await Assertions.Expect(shown).ToHaveCountAsync(1);

        await search.FillAsync("zzzz");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Aucun benchmark trouvé" })).ToBeVisibleAsync();

        await status.GetByRole(AriaRole.Link, new() { Name = "Effacer le filtre" }).ClickAsync();
        await Assertions.Expect(shown).ToHaveCountAsync(14);
        await Assertions.Expect(search).ToBeFocusedAsync();
        Assert.Equal(0, requests);
    }
}
