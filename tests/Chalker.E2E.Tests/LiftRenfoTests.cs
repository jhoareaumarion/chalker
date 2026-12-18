using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #530, ADR 0046: a Renfo to raise the PR of Back squat, planned from the PR board and saved.
public sealed class LiftRenfoTests(PostgresServer postgres)
{
    [Fact]
    public async Task A_Renfo_for_Back_squat_is_planned_from_the_PR_board_and_saved()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/prs/new");
        await page.Locator("#lift").SelectOptionAsync(new SelectOptionValue { Label = "Back squat" });
        await page.Locator("#load").FillAsync("105");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer le max" }).ClickAsync();
        await page.WaitForURLAsync("**/lifts/**");
        // The outbox sends the record a moment later.
        for (var attempt = 0; attempt < 50 && await Records(phone) == 0; attempt++)
        {
            await Task.Delay(200, TestContext.Current.CancellationToken);
        }

        await page.Visit("/prs");
        await page.GetByRole(AriaRole.Link, new() { Name = "Prévoir un renfo" }).ClickAsync();
        await page.WaitForURLAsync("**/prs/renfo");
        // Every lift can be chosen, one without a PR from its base (#681): only the limit of 2 disables a tile.
        await Assertions.Expect(page.Locator("input[data-name='Bench press']")).ToBeEnabledAsync();
        await page.Locator("input[data-name='Back squat']").CheckAsync();
        await Assertions.Expect(page.Locator("[data-count]")).ToHaveTextAsync("1 sur 2");
        await Assertions.Expect(page.Locator("input[data-name='Bench press']")).ToBeEnabledAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Voir le renfo" }).ClickAsync();

        await page.WaitForURLAsync("**/sessions/plan?lift=*");
        await Assertions.Expect(page.Locator("main section.card[aria-label='Back squat'] .eyebrow")).ToHaveTextAsync("Force · 20 min · le lift");
        // #679: the sets of the lift are swiped sideways by touch.
        var sets = page.Locator("main section.card[aria-label='Back squat'] .tiles");
        Assert.True(await sets.EvaluateAsync<bool>("e => e.scrollWidth > e.clientWidth"));
        Assert.True(await Touch.SwipeRowLeft(await Touch.Start(page), sets));
        await page.GetByRole(AriaRole.Button, new() { Name = "Planifier" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        await Assertions.Expect(page.Locator("main h1")).ToHaveTextAsync("Renfo Back squat + Force 20′");

        using var scope = phone.App.Services.CreateScope();
        var session = await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Sessions.IgnoreQueryFilters().SingleAsync(TestContext.Current.CancellationToken);
        Assert.True(session.IsPlanned);
        Assert.Single(session.PlannedLifts);
    }

    // #681: the picker, with its legend, its three signs and the cards of the chosen lifts, fits a 320 px screen.
    [Fact]
    public async Task The_picker_has_no_sideways_scroll_on_a_small_phone_with_the_three_signs_and_two_cards()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.SetViewportSizeAsync(320, 640);
        await page.Visit("/prs/renfo");
        await Assertions.Expect(page.Locator("main .lc-legend")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("main .tag-start").First).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();

        await page.Locator("input[data-name='Clean and jerk']").CheckAsync();
        await page.Locator("input[data-name='Bench press']").CheckAsync();
        await Assertions.Expect(page.Locator("[data-count]")).ToHaveTextAsync("2 sur 2");
        // The sentence of a card wraps, it does not overflow the card.
        var sentence = page.Locator("[data-chosen]:visible p.muted.small").First;
        await Assertions.Expect(sentence).ToContainTextAsync("base de départ");
        Assert.True(await sentence.EvaluateAsync<bool>("e => e.scrollWidth <= e.clientWidth"));
        await phone.AssertNoHorizontalScroll();
    }

    // #714: the line of a hold tells its load and its time, and the run gives a load to one planned without.
    [Fact]
    public async Task A_hold_without_a_PR_says_its_load_is_to_choose_then_shows_load_and_time()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.SetViewportSizeAsync(320, 700);
        string clean, hold;
        using (var scope = phone.App.Services.CreateScope())
        {
            var movements = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements;
            clean = (await movements.SingleAsync(m => m.NameKey == "clean", TestContext.Current.CancellationToken)).Id.ToString();
            hold = (await movements.SingleAsync(m => m.NameKey == "front rack hold", TestContext.Current.CancellationToken)).Id.ToString();
        }

        await page.Visit("/prs/new");
        await page.Locator("#lift").SelectOptionAsync(clean);
        await page.Locator("#load").FillAsync("70");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer le max" }).ClickAsync();
        await page.WaitForURLAsync("**/lifts/**");
        for (var attempt = 0; attempt < 50 && await Records(phone) == 0; attempt++)
        {
            await Task.Delay(200, TestContext.Current.CancellationToken);
        }

        await page.Visit($"/sessions/plan?lift={clean}");
        var line = page.Locator("main .mv-item[data-name='Front rack hold']");
        if (await line.CountAsync() == 0)
        {
            await Script.Swap(page, () => page.Locator(".mv-change button[value^='mv-edit']").Last.EvaluateAsync("b => b.click()"));
            await Script.Swap(page, () => page.Locator($"button[value^='mv-swap-'][value$='{hold}']").EvaluateAsync("b => b.click()"));
        }

        var summary = line.Locator("[data-summary]");
        await Assertions.Expect(summary).ToHaveTextAsync("Charge à choisir · 30 à 45 s");
        await Assertions.Expect(line.Locator("[data-hold-hint]")).ToBeVisibleAsync();
        await phone.AssertNoHorizontalScroll();
        await line.Locator(".set-value input").FillAsync("40");
        await Assertions.Expect(summary).ToHaveTextAsync("40 kg · 30 à 45 s");
        await Assertions.Expect(line.Locator("[data-hold-hint]")).ToBeHiddenAsync();
        await line.Locator(".set-value input").FillAsync("");
        await Assertions.Expect(summary).ToHaveTextAsync("Charge à choisir · 30 à 45 s");

        // Planned for a moment from now, left without a load: the run starts it from the empty bar.
        await page.GetByRole(AriaRole.Button, new() { Name = "Planifier" }).ClickAsync();
        await page.WaitForURLAsync(Script.SessionPage);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        var step = page.Locator("#run-plan [data-step][data-name='Front rack hold']").First;
        Assert.Equal("", await step.GetAttributeAsync("data-load") ?? "");
        Assert.Equal("true", await step.GetAttributeAsync("data-loadable"));
    }

    // #714: a plan of one hold without a load, run with « + ».
    [Fact]
    public async Task The_run_starts_the_load_of_a_hold_planned_without_one_from_the_empty_bar()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        string hold;
        using (var scope = phone.App.Services.CreateScope())
        {
            hold = (await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().Movements.SingleAsync(m => m.NameKey == "front rack hold", TestContext.Current.CancellationToken)).Id.ToString();
        }

        await RunSessionTests.Post(phone, [["Date", RunSessionTests.Soon()], ["Parts[0].Type", "accessory"], ["Parts[0].Movements[0]", hold], ["Parts[0].Qty[0].Line", "0"], ["Parts[0].Qty[0].Unit", "kg"], ["Parts[0].Qty[0].Value", ""]]);
        await page.GetByRole(AriaRole.Link, new() { Name = "Faire la séance" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Commencer" }).ClickAsync();
        var load = page.Locator("#run-sets .run-stepper strong");
        await Assertions.Expect(load).ToHaveTextAsync("–");

        await page.Locator("#run-sets [data-do=heavier]").ClickAsync();
        await Assertions.Expect(load).ToHaveTextAsync("20");
        await page.Locator("#run-sets [data-do=heavier]").ClickAsync();
        await Assertions.Expect(load).ToHaveTextAsync("22,5");
    }

    private static async Task<int> Records(Phone phone)
    {
        using var scope = phone.App.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().RepMaxRecords.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken);
    }
}
