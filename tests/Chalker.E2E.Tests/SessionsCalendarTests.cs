using System.Text.RegularExpressions;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #211, ADR 0030: what the script does with the sessions list and its calendar.
public sealed class SessionsCalendarTests(PostgresServer postgres)
{
    [Fact]
    public async Task Weeks_and_months_are_browsed_an_older_day_is_opened_and_the_list_grows()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        var today = DateOnly.FromDateTime(phone.App.Time.GetUtcNow().UtcDateTime);
        for (var i = 1; i <= 22; i++)
        {
            await Script.Log(page, today.AddDays(-3 * i), $"Run {i}");
        }

        await page.Visit("/sessions");
        var calendar = page.Locator("[data-calendar]");
        var period = calendar.Locator("[data-period]:not([hidden])");
        var weeks = calendar.Locator("[data-week]:not([hidden])");
        var thisWeek = await period.TextContentAsync();

        await calendar.Locator("[data-step='-1']").ClickAsync();
        await Assertions.Expect(period).Not.ToHaveTextAsync(thisWeek!);
        await Assertions.Expect(weeks).ToHaveCountAsync(1);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/sessions$"));

        await calendar.Locator("[data-cal-view='month']").ClickAsync();
        await Assertions.Expect(calendar).ToHaveAttributeAsync("data-view", "month");
        Assert.InRange(await weeks.CountAsync(), 4, 6);
        await calendar.Locator("[data-cal-view='week']").ClickAsync();
        await Assertions.Expect(weeks).ToHaveCountAsync(1);

        // The 22nd session is past the first 20 rows: its day loads them, then opens the list at its card.
        await calendar.Locator("[data-cal-view='month']").ClickAsync();
        var oldest = today.AddDays(-66).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var day = calendar.Locator($"a[data-date='{oldest}']");
        // Three months back at most.
        for (var i = 0; i < 3 && !await day.IsVisibleAsync(); i++)
        {
            await calendar.Locator("[data-step='-1']").ClickAsync();
        }

        await Assertions.Expect(day).ToBeVisibleAsync();

        await day.ClickAsync();

        var card = page.Locator($"li.session-fold[data-date='{oldest}']");
        await Assertions.Expect(card).ToBeInViewportAsync();
        await Assertions.Expect(card.Locator("h2 a")).ToBeFocusedAsync();
        await Assertions.Expect(day).ToHaveClassAsync(new Regex("\\bis-shown\\b"));
        await Assertions.Expect(page.Locator("li.session-fold")).ToHaveCountAsync(22);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("shown=40"));
        await Assertions.Expect(page.Locator("[data-more]")).ToHaveCountAsync(0);
        await phone.AssertNoHorizontalScroll();
    }

    [Fact]
    public async Task The_calendar_growing_does_not_move_the_page_under_it()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        var today = DateOnly.FromDateTime(phone.App.Time.GetUtcNow().UtcDateTime);
        for (var i = 1; i <= 8; i++)
        {
            await Script.Log(page, today.AddDays(-i), $"Run {i}");
        }

        await page.Visit("/sessions");
        await page.EvaluateAsync("() => window.scrollTo(0, 200)");
        var before = await page.EvaluateAsync<double>("() => window.scrollY");
        Assert.True(before > 0);

        await page.Locator("[data-cal-view='month']").ClickAsync();
        await page.WaitForTimeoutAsync(300);

        // A page that moved would be read as the athlete scrolling, and the calendar would jump to the card in view.
        Assert.Equal(before, await page.EvaluateAsync<double>("() => window.scrollY"));
    }

    // #558: a card leads to the page of its session, and the way back lands on the list at the same week.
    [Fact]
    public async Task A_card_opens_the_page_of_its_session_and_going_back_returns_to_the_same_week()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        var today = DateOnly.FromDateTime(phone.App.Time.GetUtcNow().UtcDateTime);
        var old = today.AddDays(-21);
        await Script.Log(page, old, "Run ancien");
        await Script.Log(page, today, "Run récent");
        await page.Visit("/sessions");
        var period = page.Locator("[data-calendar] [data-period]:not([hidden])");

        var day = page.Locator("[data-calendar]").Locator($"a[data-date='{old:yyyy-MM-dd}']");
        for (var i = 0; i < 4 && !await day.IsVisibleAsync(); i++)
        {
            await page.Locator("[data-calendar] [data-step='-1']").ClickAsync();
        }

        await day.ClickAsync();
        var card = page.Locator($"li.session-fold[data-date='{old:yyyy-MM-dd}']");
        await Assertions.Expect(card).ToBeInViewportAsync();
        var week = await period.TextContentAsync();

        await card.Locator("h2 a").ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(Script.SessionPage);
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync("Run ancien");
        await Assertions.Expect(page.Locator("main details")).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Link, new() { Name = "Retour aux séances" }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/sessions#session-"));
        await Assertions.Expect(card).ToBeInViewportAsync();
        await Assertions.Expect(period).ToHaveTextAsync(week!);
    }

    [Fact]
    public async Task Older_sessions_are_added_as_the_end_comes_near()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        var today = DateOnly.FromDateTime(phone.App.Time.GetUtcNow().UtcDateTime);
        for (var i = 1; i <= 22; i++)
        {
            await Script.Log(page, today.AddDays(-i), $"Run {i}");
        }

        await page.Visit("/sessions");
        var cards = page.Locator("li.session-fold");
        await Assertions.Expect(cards).ToHaveCountAsync(20);

        await page.Locator("[data-more]").ScrollIntoViewIfNeededAsync();

        await Assertions.Expect(cards).ToHaveCountAsync(22);
    }
}
