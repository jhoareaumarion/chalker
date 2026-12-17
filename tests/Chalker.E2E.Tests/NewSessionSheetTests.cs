using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #604: « Faire une séance » on the home page opens the sheet of « Nouvelle séance ».
public sealed class NewSessionSheetTests(PostgresServer postgres)
{
    [Fact]
    public async Task Faire_une_seance_opens_the_sheet_of_ways_to_start()
    {
        await using var phone = await Phone.Open(postgres, configure: app =>
        {
            app.Settings["Chalker:PhotoReading:BaseUrl"] = "https://llm.test";
            app.Settings["Chalker:PhotoReading:ApiKey"] = "test-key";
        });
        var page = phone.Page;
        await page.Visit("/");

        await page.GetByRole(AriaRole.Link, new() { Name = "Faire une séance" }).ClickAsync();

        var sheet = page.Locator("dialog[data-sheet]");
        await Assertions.Expect(sheet).ToBeVisibleAsync();
        await Assertions.Expect(sheet.Locator(".row-title")).ToHaveTextAsync(["Benchmark", "Personnalisée", "Prendre le tableau en photo", "Choisir une photo"]);
        Assert.Equal("/", new Uri(page.Url).AbsolutePath);
    }
}
