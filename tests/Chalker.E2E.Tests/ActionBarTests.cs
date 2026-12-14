using System.Buffers.Text;
using System.Security.Cryptography;
using Chalker.Web.Tests.Infrastructure;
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
