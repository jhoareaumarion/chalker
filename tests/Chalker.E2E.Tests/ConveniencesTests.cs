using System.Text.RegularExpressions;
using Chalker.Web.Data;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// The smaller things the first-party script does in a form or a page.
public sealed class ConveniencesTests(PostgresServer postgres)
{
    [Fact]
    public async Task A_form_reacts_before_it_is_sent()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/sessions/new");

        // #33: the total duration of an EMOM.
        await page.GetByRole(AriaRole.Radio, new() { Name = "EMOM" }).CheckAsync();
        await page.Locator("#p1-len").FillAsync("90");
        await page.Locator("#p1-count").FillAsync("7");
        await Assertions.Expect(page.Locator("#p1-total")).ToHaveTextAsync("10:30");

        // #32: "Cap atteint" needs a time cap.
        await page.GetByRole(AriaRole.Radio, new() { Name = "For Time" }).CheckAsync();
        await Assertions.Expect(page.Locator("#p1-out-capped")).ToBeDisabledAsync();
        await page.Locator("#p1-cap-min").FillAsync("12");
        await Assertions.Expect(page.Locator("#p1-out-capped")).ToBeEnabledAsync();

        // The menu of a movement line closes on Escape.
        await page.Locator("#p1-mv-open").ClickAsync();
        await Script.Tick(page, "Burpee");
        await page.Locator("#p1-pick [data-add]").ClickAsync();
        var menu = page.Locator(".line-menu");
        await menu.Locator("summary").ClickAsync();
        await Assertions.Expect(menu).ToHaveAttributeAsync("open", "");
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(menu).Not.ToHaveAttributeAsync("open", "");
    }

    [Fact]
    public async Task The_skillsets_of_the_tree_are_stepped_through_on_a_phone()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/skills/tree/pulling");
        var picker = page.Locator("[data-family-picker]");
        var next = picker.Locator("[data-step='1']");

        await Assertions.Expect(picker.Locator(".picker-dots i.is-shown")).ToHaveCountAsync(3);
        await next.ClickAsync();

        await Assertions.Expect(picker.Locator("[data-step='-1']")).ToHaveAttributeAsync("aria-disabled", "false");
        await Assertions.Expect(picker.Locator(".picker-row")).ToHaveClassAsync(new Regex("\\bmore-before\\b"));
    }

    // The row slides by itself once, on a first visit, to show that it can be swiped: a press then is not undone.
    [Theory]
    [InlineData(0)]
    [InlineData(200)]
    [InlineData(600)]
    public async Task An_arrow_pressed_while_the_skillsets_show_that_they_slide_moves_them(int after)
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/skills/tree/pulling");

        // Pressed in the page, at this moment of the slide.
        await page.EvaluateAsync(
            """
            async (after) => {
              const picker = document.querySelector('[data-family-picker]');
              while (!picker.querySelector('.is-hinting')) {
                await new Promise((done) => setTimeout(done, 5));
              }
              await new Promise((done) => setTimeout(done, after));
              picker.querySelector('[data-step="1"]').click();
              // Past the end of the slide and of the glide.
              await new Promise((done) => setTimeout(done, 2000));
            }
            """, after);

        // One group on, as at any other time: the first skillsets are out of sight.
        await Assertions.Expect(page.Locator("[data-family-picker] .picker-row")).ToHaveClassAsync(new Regex("\\bmore-before\\b"));
        await Assertions.Expect(page.Locator("[data-family-picker] .picker-dots i").Nth(2)).Not.ToHaveClassAsync(new Regex("is-shown"));
        await Assertions.Expect(page.Locator("[data-family-picker] .picker-dots i").Nth(3)).ToHaveClassAsync(new Regex("is-shown"));
    }

    [Fact]
    public async Task The_skillset_tiles_of_the_home_page_are_stepped_through_on_a_phone()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/");
        var previous = page.GetByRole(AriaRole.Button, new() { Name = "Skillset précédent" });
        var next = page.GetByRole(AriaRole.Button, new() { Name = "Skillset suivant" });
        var tiles = page.Locator(".family-tiles .family-tile");

        await Assertions.Expect(previous).ToHaveAttributeAsync("aria-disabled", "true");

        // Beside the tiles, never over them.
        var tile = (await tiles.First.BoundingBoxAsync())!;
        var left = (await previous.BoundingBoxAsync())!;
        var right = (await next.BoundingBoxAsync())!;
        Assert.True(left.X + left.Width <= tile.X);
        Assert.True(tile.X + tile.Width <= right.X);

        await next.ClickAsync();

        // One tile per press: the second one snaps where the first was.
        await Assertions.Expect(previous).ToHaveAttributeAsync("aria-disabled", "false");
        await Assertions.Expect(tiles.Nth(1)).ToBeInViewportAsync(new() { Ratio = 1 });
        await Assertions.Expect(tiles.Nth(0)).Not.ToBeInViewportAsync(new() { Ratio = 0.5f });
        Assert.Equal("/", new Uri(page.Url).AbsolutePath);

        // At the end, the arrow is dimmed.
        var count = await tiles.CountAsync();
        for (var i = 2; i < count; i++)
        {
            await next.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(tiles.Nth(i)).ToBeInViewportAsync(new() { Ratio = 1 });
        }

        await Assertions.Expect(next).ToHaveAttributeAsync("aria-disabled", "true");

        // Three columns: nothing to step through.
        await page.SetViewportSizeAsync(1000, 740);
        await Assertions.Expect(previous).ToBeHiddenAsync();
        await Assertions.Expect(next).ToBeHiddenAsync();
    }

    // #450: the arrows of the skillset tiles, on a row of movement tiles that does not fit; none on a row that fits.
    [Fact]
    public async Task The_movement_tiles_of_a_session_card_are_stepped_through_when_they_do_not_fit()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        string[] ids;
        await using (var scope = phone.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            ids = [.. (await db.Movements.OrderBy(m => m.NameKey).Take(4).ToListAsync(TestContext.Current.CancellationToken)).Select(m => m.Id.ToString())];
        }

        var today = DateOnly.FromDateTime(phone.App.Time.GetUtcNow().UtcDateTime);
        await page.Visit("/sessions/new");
        await PostSession(page, today.AddDays(-1), ids);
        await PostSession(page, today.AddDays(-2), ids[..1]);
        await page.Visit("/sessions");

        var cards = page.Locator("li.session-fold");
        var many = cards.Nth(0).Locator(".tiles-nav");
        var previous = many.GetByRole(AriaRole.Button, new() { Name = "Mouvement précédent" });
        var next = many.GetByRole(AriaRole.Button, new() { Name = "Mouvement suivant" });
        var tiles = many.Locator(".tile");

        await Assertions.Expect(tiles).ToHaveCountAsync(4);
        await Assertions.Expect(previous).ToHaveAttributeAsync("aria-disabled", "true");

        // Beside the tiles, never over them.
        var row = (await many.Locator(".tiles").BoundingBoxAsync())!;
        var left = (await previous.BoundingBoxAsync())!;
        var right = (await next.BoundingBoxAsync())!;
        Assert.True(left.X + left.Width <= row.X);
        Assert.True(row.X + row.Width <= right.X);

        // The tile arrows move the tiles only, never the calendar's week (#555).
        var period = page.Locator("[data-calendar] [data-period]:not([hidden])");
        var shown = await period.InnerTextAsync();

        await next.ClickAsync();
        await Assertions.Expect(previous).ToHaveAttributeAsync("aria-disabled", "false");
        Assert.Equal(shown, await period.InnerTextAsync());
        await Assertions.Expect(tiles.Nth(0)).Not.ToBeInViewportAsync(new() { Ratio = 1 });

        // A row that fits has no arrows.
        var one = cards.Nth(1).Locator(".tiles-nav");
        await Assertions.Expect(one.Locator(".tile")).ToHaveCountAsync(1);
        await Assertions.Expect(one.Locator(".picker-arrow")).ToHaveCountAsync(2);
        await Assertions.Expect(one.Locator(".picker-arrow:visible")).ToHaveCountAsync(0);

        // Wide enough for all four: the arrows go.
        await page.SetViewportSizeAsync(1000, 740);
        await Assertions.Expect(previous).ToBeHiddenAsync();
        await Assertions.Expect(next).ToBeHiddenAsync();
        await phone.AssertNoHorizontalScroll();
    }

    // #679: the tiles lie above the card's stretched link, so that a swipe on them scrolls the row, by touch.
    [Fact]
    public async Task The_movement_tiles_of_a_session_card_are_swiped_by_touch_and_a_tap_still_opens_the_session()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        string[] ids;
        await using (var scope = phone.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChalkerDbContext>();
            ids = [.. (await db.Movements.OrderBy(m => m.NameKey).Take(4).ToListAsync(TestContext.Current.CancellationToken)).Select(m => m.Id.ToString())];
        }

        var today = DateOnly.FromDateTime(phone.App.Time.GetUtcNow().UtcDateTime);
        await page.Visit("/sessions/new");
        await PostSession(page, today.AddDays(-1), ids);
        // Older sessions, so that the page is long enough to scroll.
        for (var days = 2; days <= 7; days++)
        {
            await PostSession(page, today.AddDays(-days), ids[..1]);
        }

        await page.Visit("/sessions");

        var touch = await Touch.Start(page);
        var row = page.Locator("li.session-fold .tiles").First;
        await Assertions.Expect(row.Locator(".tile")).ToHaveCountAsync(4);
        await Touch.Center(row);
        var box = (await row.BoundingBoxAsync())!;
        var (x, y) = (box.X + (box.Width * 0.8), box.Y + (box.Height / 2));

        // A horizontal swipe started on a tile scrolls the row.
        Assert.Equal(0, await row.EvaluateAsync<double>("e => e.scrollLeft"));
        await Touch.Swipe(touch, x, y, x - 150, y);
        await Assertions.Expect(page.Locator("li.session-fold .tile").Nth(0)).Not.ToBeInViewportAsync(new() { Ratio = 1 });
        Assert.True(await row.EvaluateAsync<double>("e => e.scrollLeft") > 50);
        Assert.EndsWith("/sessions", new Uri(page.Url).AbsolutePath);

        // A vertical swipe on a tile scrolls the page.
        var before = await page.EvaluateAsync<double>("() => window.scrollY");
        await Touch.Swipe(touch, x, y, x, y - 200);
        Assert.True(await page.EvaluateAsync<double>("() => window.scrollY") > before);

        // A tap on a tile opens the session.
        await Touch.Center(row);
        box = (await row.BoundingBoxAsync())!;
        await Touch.Tap(touch, box.X + (box.Width / 2), box.Y + (box.Height / 2));
        await page.WaitForURLAsync(new Regex("/sessions/[0-9a-f-]{36}$"));
    }

    private static async Task PostSession(IPage page, DateOnly date, string[] movements)
    {
        string[][] fields =
        [
            ["Date", date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)], ["Parts[0].Type", "accessory"],
            .. movements.Select((id, i) => new[] { $"Parts[0].Movements[{i}]", id }),
        ];
        var status = await page.EvaluateAsync<int>(
            """
            async (fields) => {
              const body = new URLSearchParams(fields);
              const form = new DOMParser().parseFromString(await (await fetch('/sessions/new')).text(), 'text/html');
              body.set('__RequestVerificationToken', form.querySelector('form:has(#date) [name=__RequestVerificationToken]').value);
              const response = await fetch('/sessions/new', { method: 'POST', body });
              return response.redirected ? response.status : 0;
            }
            """,
            fields);
        Assert.Equal(200, status);
    }

    [Fact]
    public async Task A_bug_report_carries_the_device_and_the_page_seen_before()
    {
        // The page exists only with a token; nothing is sent here.
        await using var phone = await Phone.Open(postgres, configure: app => app.Settings["Chalker:BugReport:Token"] = "test-token");
        var page = phone.Page;
        await page.Visit("/prs");
        await page.Visit("/bug-report");

        await Assertions.Expect(page.Locator("input[name=From]")).ToHaveValueAsync("/prs");
        await Assertions.Expect(page.Locator("input[name=Device]")).ToHaveValueAsync(new Regex("viewport 360x740, browser tab"));
    }
}
