using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #677, #707: in Profil, « Sexe » is saved as soon as it is chosen; there is no « Enregistrer ».
public sealed class SexSaveTests(PostgresServer postgres)
{
    // The page the save redirects to; the query value is written « True » by the redirect.
    private static bool Saved(IResponse response) => response.Url.EndsWith("/profile?sexSaved=True", StringComparison.OrdinalIgnoreCase);

    [Fact]
    public async Task Choosing_saves_at_once_and_the_keyboard_can_go_on()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.Visit("/profile");
        var section = page.Locator("section[aria-labelledby=h-sex]");
        await Assertions.Expect(section.Locator("button")).ToHaveCountAsync(0);

        // Each save is a post and a redirect: wait for the page that follows, not for the radio the athlete just
        // changed, which is checked on the old page too. The confirmation alone is the alert: the net bars become
        // [role=status] only when the script has run, which is what made a broad locator flaky.
        var alert = page.Locator(".alert-success[role=status]");
        await page.RunAndWaitForResponseAsync(() => section.GetByLabel("Femme").CheckAsync(), Saved);
        await Assertions.Expect(alert).ToContainTextAsync("Choix enregistré.");
        await Assertions.Expect(section.GetByLabel("Femme")).ToBeCheckedAsync();
        await Assertions.Expect(section.GetByLabel("Femme")).ToBeFocusedAsync();

        // An arrow key changes the choice, which is saved too, and the focus stays on the group.
        await page.RunAndWaitForResponseAsync(() => page.Keyboard.PressAsync("ArrowLeft"), Saved);
        await Assertions.Expect(alert).ToContainTextAsync("Choix enregistré.");
        await Assertions.Expect(section.GetByLabel("Homme")).ToBeCheckedAsync();
        await Assertions.Expect(section.GetByLabel("Homme")).ToBeFocusedAsync();

        await page.Visit("/profile");
        await Assertions.Expect(section.GetByLabel("Homme")).ToBeCheckedAsync();
    }

    [Fact]
    public async Task Without_the_script_there_is_no_button_at_all()
    {
        await using var phone = await Phone.Open(postgres);
        var bare = await phone.PageWithoutScript();
        await bare.GotoAsync("/profile");
        var section = bare.Locator("section[aria-labelledby=h-sex]");

        await Assertions.Expect(section.GetByLabel("Homme")).ToBeVisibleAsync();
        await Assertions.Expect(section.Locator("button")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task A_choice_made_before_the_script_started_is_saved_at_start_and_not_saved_again()
    {
        await using var phone = await Phone.Open(postgres);
        var page = await phone.PageWithoutServiceWorker();
        var release = new TaskCompletionSource();
        await page.RouteAsync("**/assets/sessions.js*", async route =>
        {
            await release.Task;
            await route.ContinueAsync();
        });

        await page.GotoAsync("/profile", new() { WaitUntil = WaitUntilState.Commit });
        var section = page.Locator("section[aria-labelledby=h-sex]");
        await section.GetByLabel("Femme").CheckAsync();
        await page.RunAndWaitForResponseAsync(async () => release.SetResult(), Saved);

        await Assertions.Expect(page.Locator(".alert-success[role=status]")).ToContainTextAsync("Choix enregistré.");
        await Assertions.Expect(section.GetByLabel("Femme")).ToBeCheckedAsync();
        // The page that follows the save does not post again.
        var posts = 0;
        page.Request += (_, request) => posts += request.Method == "POST" ? 1 : 0;
        await page.WaitForTimeoutAsync(500);
        Assert.Equal(0, posts);
    }
}
