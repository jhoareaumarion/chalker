using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #546: the lift picker of a PR session says, as lifts are chosen, which tiles interfere with them, and filters by name or keyword.
public sealed class PrPickerTests(PostgresServer postgres)
{
    [Fact]
    public async Task A_chosen_lift_makes_every_tile_that_interferes_with_it_say_so_and_nothing_moves()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/prs/session");
        var tile = (string name) => page.Locator($"li:has(input[data-name='{name}'])");
        var order = await page.Locator("main input[name=lift]").EvaluateAllAsync<string[]>("boxes => boxes.map(b => b.dataset.name)");

        await Assertions.Expect(page.Locator("[data-lift-search]")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-pr-picker] [data-warn]:not([hidden])")).ToHaveCountAsync(0);

        // The warning is on the tiles of the same movement (strong) and of a related one (moderate), not on the chosen lift.
        await page.Locator("input[data-name='Back squat']").CheckAsync();
        await Assertions.Expect(tile("Front squat").Locator("[data-warn]")).ToHaveTextAsync("Gêne Back squat");
        await Assertions.Expect(tile("Snatch").Locator("[data-warn]")).ToHaveTextAsync("Gêne Back squat");
        await Assertions.Expect(tile("Deadlift").Locator("[data-warn]")).ToHaveTextAsync("Peut gêner Back squat");
        await Assertions.Expect(tile("Bench press").Locator("[data-warn]")).ToBeHiddenAsync();
        await Assertions.Expect(tile("Back squat").Locator("[data-warn]")).ToBeHiddenAsync();

        // The chosen lift has its card, and says why once another interferes.
        var card = page.Locator("[data-chosen]:not([hidden])");
        await Assertions.Expect(card).ToHaveCountAsync(1);
        await Assertions.Expect(card.Locator("[data-warn-chosen]")).ToBeHiddenAsync();
        await page.Locator("input[data-name='Deadlift']").CheckAsync();
        await Assertions.Expect(card.Locator("[data-warn-chosen]").First).ToHaveTextAsync("Peut gêner Deadlift : les deux font travailler les hanches et le bas du dos");
        await Assertions.Expect(page.Locator("[data-count]")).ToHaveTextAsync("2 sur 3");
        await page.Locator("input[data-name='Front squat']").CheckAsync();
        await Assertions.Expect(tile("Snatch").Locator("[data-warn]")).ToHaveTextAsync("Gêne tes 2 lifts");

        // At three, the other tiles cannot be ticked, and nothing was reordered or removed.
        await Assertions.Expect(page.Locator("input[data-name='Bench press']")).ToBeDisabledAsync();
        Assert.Equal(order, await page.Locator("main input[name=lift]").EvaluateAllAsync<string[]>("boxes => boxes.map(b => b.dataset.name)"));

        // Another rep count shows its own load to beat.
        await page.Locator("[data-chosen]:not([hidden]) >> nth=0").Locator("input[value='3']").CheckAsync();
        await Assertions.Expect(page.Locator("[data-chosen]:not([hidden]) >> nth=0").Locator("[data-beat-line]")).ToHaveTextAsync("Pas encore de PR : la séance part de la barre à vide.");
    }

    [Fact]
    public async Task The_search_finds_a_lift_by_its_name_or_a_keyword_accents_ignored()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/prs/session");
        var shown = page.Locator("li[data-keywords]:not([hidden])");
        var status = page.Locator("#lift-q-status");

        await Assertions.Expect(status).ToHaveTextAsync("24 lifts");
        await page.Locator("#lift-q").FillAsync("arrache");
        await Assertions.Expect(shown).ToHaveCountAsync(3);
        await Assertions.Expect(status).ToHaveTextAsync("3 lifts sur 24");
        await Assertions.Expect(page.Locator("h2.lift-group-title:visible")).ToHaveTextAsync(["Snatch"]);

        await page.Locator("#lift-q").FillAsync("front squat");
        await Assertions.Expect(shown).ToHaveCountAsync(1);
        await Assertions.Expect(status).ToHaveTextAsync("1 lift sur 24");

        await page.Locator("#lift-q").FillAsync("zzzz");
        await Assertions.Expect(status).ToHaveTextAsync("Aucun lift");
        await page.Locator("#lift-q").FillAsync("");
        await Assertions.Expect(shown).ToHaveCountAsync(24);
    }

    // #821, ADR 0056: from the choice of a lift to its plan. Only the browser asks the server for the chart of changed sets.
    [Fact]
    public async Task The_proposal_opens_on_the_summary_and_its_chart_follows_a_load_changed()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/prs/new");
        await page.Locator("#lift").SelectOptionAsync(new SelectOptionValue { Label = "Back squat" });
        await page.Locator("#reps-1").CheckAsync();
        await page.Locator("#load").FillAsync("105");
        await page.Locator("main form button[type=submit]").ClickAsync();
        await page.WaitForURLAsync("**/lifts/**");
        await page.Visit("/prs/session");
        await page.Locator("input[data-name='Back squat']").CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Voir la séance" }).ClickAsync();

        await StepsTests.AssertStep(page, "Ta séance");
        var address = page.Url;
        var card = page.Locator("[data-cards] > li");
        await Assertions.Expect(page.Locator("[data-length]")).ToHaveTextAsync("≈ 20 min · 1 lift");
        await Assertions.Expect(card).ToHaveCountAsync(1);
        await Assertions.Expect(card.Locator(".part-kind")).ToHaveTextAsync("Force · 20 min · 1RM");
        await Assertions.Expect(card.Locator(".lc-label-target")).ToHaveTextAsync("Cible 107,5 kg");
        await Assertions.Expect(card.Locator(".part-label .tag-modified")).ToHaveCountAsync(0);
        // What folds on the card is not its link.
        await card.Locator("details:not(.line-menu) summary").ClickAsync();
        await Assertions.Expect(card.Locator(".tiles").First).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();

        async Task Load(string kg)
        {
            await card.Locator("a.stretched").ClickAsync();
            await page.Locator("[data-rows] [data-open-line]").Last.ClickAsync();
            await page.Locator("#st-load").FillAsync(kg);
            await StepsTests.Continue(page, "OK");
            await StepsTests.Continue(page, "OK");
            await StepsTests.AssertStep(page, "Ta séance");
        }

        await Load("110");
        await Assertions.Expect(card.Locator(".lc-label-target")).ToHaveTextAsync("Cible 110 kg");
        await Assertions.Expect(card.Locator(".delta-up")).ToContainTextAsync("+5");
        await Assertions.Expect(card.Locator(".part-label .tag-modified")).ToBeVisibleAsync();

        // Without a network the sets can be changed, no chart of other loads is shown, and nothing is sent or queued.
        await phone.CutNetwork();
        await Load("112,5");
        await Assertions.Expect(card.Locator("[data-none]")).ToHaveTextAsync("Graphique indisponible sans réseau. Tes séries sont à jour.");
        await Assertions.Expect(card.Locator(".load-chart")).ToHaveCountAsync(0);
        await Assertions.Expect(card.Locator(".sets-view")).ToContainTextAsync("112,5");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Planifier" })).ToBeDisabledAsync();
        await phone.RestoreNetwork();
        await Assertions.Expect(card.Locator(".lc-label-target")).ToHaveTextAsync("Cible 112,5 kg", new() { Timeout = 30_000 });

        // A past date is refused on its page; what was changed is found again at the same address.
        await page.Locator("[data-results]").ClickAsync();
        await page.Locator("#date").FillAsync(StepsTests.InDays(phone, -1));
        await StepsTests.Continue(page, "OK");
        await Assertions.Expect(page.Locator("#date-err")).ToBeVisibleAsync();
        await page.Locator("#date").FillAsync(StepsTests.InDays(phone, 1));
        await StepsTests.Continue(page, "OK");
        await page.Visit("/prs");
        await page.Visit(new Uri(address).PathAndQuery);
        await Assertions.Expect(page.Locator("[data-draft-notice]")).ToBeVisibleAsync();
        await Assertions.Expect(card.Locator(".lc-label-target")).ToHaveTextAsync("Cible 112,5 kg");

        await page.GetByRole(AriaRole.Button, new() { Name = "Planifier" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync("112,5");
        await page.Visit(new Uri(address).PathAndQuery);
        await Assertions.Expect(card.Locator(".lc-label-target")).ToHaveTextAsync("Cible 107,5 kg");
    }
}
