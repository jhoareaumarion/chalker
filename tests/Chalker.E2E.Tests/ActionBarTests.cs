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
        foreach (var path in new[] { "/prs/new", "/sessions/new" })
        {
            await page.Visit(path);
            var save = (await page.Locator(".actionbar button[type=submit]").BoundingBoxAsync())!;
            var tabs = (await page.Locator(".mainnav").BoundingBoxAsync())!;
            Assert.True(save.Y + save.Height <= tabs.Y, $"{path}: the button ends at {save.Y + save.Height}, the tab bar starts at {tabs.Y}.");
        }
    }
}
