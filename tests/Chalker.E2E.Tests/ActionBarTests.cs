using System.Buffers.Text;
using System.Security.Cryptography;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

public sealed class ActionBarTests(PostgresServer postgres)
{
    [Fact]
    public async Task The_save_button_of_a_form_is_not_hidden_under_the_tab_bar()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        foreach (var path in new[] { "/prs/new", "/sessions/new", "/profile/run", "/profile/standards", "/profile/time-zone" })
        {
            await page.Visit(path);
            var save = (await page.Locator(".actionbar button[type=submit]").BoundingBoxAsync())!;
            var tabs = (await page.Locator(".mainnav").BoundingBoxAsync())!;
            Assert.True(save.Y + save.Height <= tabs.Y, $"{path}: the button ends at {save.Y + save.Height}, the tab bar starts at {tabs.Y}.");
        }
    }

    // #678: the bar of a form is against the tab bar whatever the length of the page and the scroll position, and the end of
    // the page is not hidden behind it, with one, two or three buttons, or a button on two lines. A long form, a short page,
    // a page with two buttons, a page with a button on two lines (its text does not fit) and the PR board, which has three.
    [Fact]
    public async Task The_bar_is_against_the_tab_bar_and_hides_no_content_on_a_long_a_short_and_a_wrapped_page()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        var today = DateOnly.FromDateTime(phone.App.Time.GetUtcNow().UtcDateTime);
        await Script.Log(page, today, "Run");
        foreach (var lift in new[] { "Back squat", "Deadlift", "Snatch" })
        {
            await page.Visit("/prs/new");
            await page.Locator("#lift").SelectOptionAsync(new SelectOptionValue { Label = lift });
            await page.Locator("#load").FillAsync("105");
            await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer le max" }).ClickAsync();
            await page.WaitForURLAsync("**/lifts/**");
        }

        // The outbox sends the records a moment later.
        for (var attempt = 0; attempt < 50 && await Records(phone) < 3; attempt++)
        {
            await Task.Delay(200, TestContext.Current.CancellationToken);
        }

        await page.Visit("/sessions");
        var session = (await page.Locator("li.session-fold a[href^='/sessions/']").First.GetAttributeAsync("href"))!.Split('/')[2];
        await page.Visit("/prs");
        var record = (await page.Locator("a[href^='/lifts/']").First.GetAttributeAsync("href"))!;
        await page.Visit(record);
        var edit = (await page.Locator("a[href$='/edit']").First.GetAttributeAsync("href"))!;
        await page.Visit("/prs/renfo");
        await page.Locator("input[data-name='Back squat']").CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Voir le renfo" }).ClickAsync();
        await page.WaitForURLAsync("**/sessions/plan?lift=*");
        var plan = new Uri(page.Url).PathAndQuery;

        foreach (var (width, height) in new[] { (384, 694), (384, 394) })
        {
            await page.SetViewportSizeAsync(width, height);
            // Long form.
            await AssertAgainstTheTabBar(page, "/sessions/new");
            // Short page.
            await AssertAgainstTheTabBar(page, $"/sessions/{session}/rpe");
            // Two buttons, on a form that starts below the screen.
            await AssertAgainstTheTabBar(page, plan);
            // Two buttons, the second on two lines.
            await AssertAgainstTheTabBar(page, $"/sessions/{session}/delete");
            // A button on two lines.
            await AssertAgainstTheTabBar(page, edit, wrapped: true);
            // Three buttons.
            await AssertAgainstTheTabBar(page, "/prs");

            // An error message is part of the end of the page.
            await page.Visit("/prs/new");
            // The browser reports the refusal (422) in the console.
            phone.ExpectErrors = true;
            await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer le max" }).ClickAsync();
            await Assertions.Expect(page.Locator("main .error-msg").First).ToBeVisibleAsync();
            await AssertBar(page, "/prs/new (refused)", wrapped: false);
            phone.ExpectErrors = false;
        }
    }

    private static async Task AssertAgainstTheTabBar(IPage page, string path, bool wrapped = false)
    {
        await page.Visit(path);
        await AssertBar(page, path, wrapped);
    }

    private static async Task AssertBar(IPage page, string path, bool wrapped)
    {
        var viewport = page.ViewportSize!;
        foreach (var place in new[] { "top", "middle", "end" })
        {
            var at = await page.EvaluateAsync<double[]>(
                """
                (place) => {
                  const room = document.documentElement.scrollHeight - innerHeight;
                  window.scrollTo(0, place === 'top' ? 0 : place === 'middle' ? room / 2 : room);
                  const bar = document.querySelector('main .actionbar').getBoundingClientRect();
                  const tabs = document.querySelector('.mainnav').getBoundingClientRect();
                  const button = document.querySelector('main .actionbar .btn').getBoundingClientRect();
                  // The lowest piece of content that is not in the bar.
                  let lowest = 0;
                  for (const e of document.querySelectorAll('main *')) {
                    if (e.closest('.actionbar') || e.children.length || !e.checkVisibility()) continue;
                    lowest = Math.max(lowest, e.getBoundingClientRect().bottom);
                  }
                  return [tabs.top - bar.bottom, bar.top - lowest, scrollY - room, button.height];
                }
                """,
                place);
            var (gap, clear, left, button) = (at[0], at[1], at[2], at[3]);
            var where = $"{path} at {viewport.Width}x{viewport.Height}, {place} of the page";
            // The tab bar's own border is 1 px.
            Assert.True(Math.Abs(gap) <= 1.5, $"{where}: the bar is {gap:F1} px above the tab bar.");
            if (place == "end")
            {
                Assert.True(left >= -1, $"{where}: the page is not at its end.");
                Assert.True(clear >= -0.5, $"{where}: the last content is {-clear:F1} px under the bar.");
            }

            if (wrapped)
            {
                Assert.True(button > 58, $"{where}: the button has the height of one line, {button:F1} px.");
            }
        }
    }

    private static async Task<int> Records(Phone phone)
    {
        using var scope = phone.App.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<Chalker.Web.Data.ChalkerDbContext>().RepMaxRecords.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken);
    }

    // #363: the pages of the settings menu fit a 320 px screen, and the script says the state of notifications.
    [Fact]
    public async Task The_settings_pages_fit_a_small_phone()
    {
        using var vapid = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var key = vapid.ExportParameters(true);
        await using var phone = await Phone.Open(postgres, configure: app =>
        {
            app.Settings["Chalker:Push:PublicKey"] = Base64Url.EncodeToString([4, .. key.Q.X!, .. key.Q.Y!]);
            app.Settings["Chalker:Push:PrivateKey"] = Base64Url.EncodeToString(key.D!);
        });
        var page = phone.Page;
        await page.SetViewportSizeAsync(320, 640);
        foreach (var path in new[] { "/profile", "/profile/run", "/profile/standards", "/profile/time-zone", "/profile/notifications" })
        {
            await page.Visit(path);
            await Assertions.Expect(page.Locator("main h1")).ToBeVisibleAsync();
            // The row of the profile and the page of the notifications: one state, filled in by the script.
            if (path is "/profile" or "/profile/notifications")
            {
                await Assertions.Expect(page.Locator("main [data-push-state]:visible")).ToHaveCountAsync(1);
            }

            await phone.AssertNoHorizontalScroll();
        }
    }
}
