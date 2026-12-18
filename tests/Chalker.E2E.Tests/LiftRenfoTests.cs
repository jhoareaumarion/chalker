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

    private static async Task<int> Records(Phone phone)
    {
        using var scope = phone.App.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ChalkerDbContext>().RepMaxRecords.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken);
    }
}
