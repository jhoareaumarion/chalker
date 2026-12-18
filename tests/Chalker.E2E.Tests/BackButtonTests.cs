using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #686: a page that answered a form is `no-store` (ADR 0004), so the browser has no copy of it and, going back, would
// ask to send the form again. The first-party script replaces the history entry by itself, which turns the entry into
// a plain GET of the address.
public sealed class BackButtonTests(PostgresServer postgres)
{
    [Fact]
    public async Task Back_to_a_refused_form_shows_the_page_and_sends_nothing()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        var posts = CountPosts(page);
        await page.Visit("/start/maxes");

        await page.Locator("#front-squat").FillAsync("1OO");
        await page.GetByRole(AriaRole.Button, new() { Name = "Terminer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".error-summary")).ToBeVisibleAsync();
        Assert.Single(posts);

        await Leave(page);
        await page.GoBackAsync();

        await Assertions.Expect(page.Locator("#front-squat")).ToBeVisibleAsync();
        Assert.Single(posts);
        await AssertNoStore(page);
    }

    [Fact]
    public async Task Back_to_the_form_filled_from_a_photo_shows_the_page_and_sends_nothing()
    {
        await using var phone = await Phone.Open(postgres, configure: app =>
        {
            app.Settings["Chalker:PhotoReading:BaseUrl"] = "https://llm.test";
            app.Settings["Chalker:PhotoReading:ApiKey"] = "test-key";
        });
        var page = phone.Page;
        var posts = CountPosts(page);
        await page.Visit("/sessions/choose/wod");

        // Not an image: the answer is the form with a message, as for any reading that fails.
        await page.Locator("#photo-gallery").SetInputFilesAsync(new FilePayload { Name = "board.txt", MimeType = "text/plain", Buffer = "no"u8.ToArray() });
        await page.WaitForURLAsync("**/sessions/new?handler=photo");
        Assert.Single(posts);

        await Leave(page);
        await page.GoBackAsync();

        await Assertions.Expect(page.Locator("#session-form")).ToBeVisibleAsync();
        Assert.Single(posts);
        await AssertNoStore(page);
    }

    [Fact]
    public async Task Back_from_the_other_lifts_of_the_onboarding_shows_step_2_and_sends_nothing()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        var posts = CountPosts(page);
        await page.Visit("/start/maxes");

        await page.GetByRole(AriaRole.Button, new() { Name = "Ajouter" }).First.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Ajouter d'autres lifts" })).ToBeVisibleAsync();
        Assert.Single(posts);

        await Leave(page);
        await page.GoBackAsync();

        Assert.Equal("/start/maxes", new Uri(page.Url).AbsolutePath);
        Assert.Single(posts);
        await AssertNoStore(page);
    }

    private static List<IRequest> CountPosts(IPage page)
    {
        var posts = new List<IRequest>();
        page.Request += (_, request) =>
        {
            if (request.Method == "POST")
            {
                posts.Add(request);
            }
        };
        return posts;
    }

    // The page that answered the form is left for another one, then the back button is pressed.
    private static async Task Leave(IPage page)
    {
        // Its script replaces the entry that answered the form: left before that, going back fails (ERR_CACHE_MISS).
        await page.WaitForLoadStateAsync();
        await page.Visit("/prs");
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/prs$"));
    }

    private static async Task AssertNoStore(IPage page)
    {
        var response = await page.ReloadAsync();
        Assert.Contains("no-store", response!.Headers["cache-control"], StringComparison.Ordinal);
    }
}
