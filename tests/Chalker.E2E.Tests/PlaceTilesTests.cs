using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #497: checking a place tile (bold text and a tick) must not resize any tile, nor wrap a label differently.
public sealed class PlaceTilesTests(PostgresServer postgres)
{
    [Theory]
    [InlineData(320)]
    [InlineData(360)]
    [InlineData(412)]
    [InlineData(768)]
    public async Task Checking_a_place_tile_resizes_no_tile_and_breaks_no_word(int width)
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await page.SetViewportSizeAsync(width, 800);
        await page.Visit("/skills/renfo?skillset=pulling");
        var radios = page.Locator(".seg .seg-item input");
        var count = await radios.CountAsync();
        Assert.True(count >= 3);

        var before = await Boxes(page);
        for (var i = 0; i < count; i++)
        {
            await radios.Nth(i).CheckAsync();
            Assert.Equal(before, await Boxes(page));
            Assert.True(await page.EvaluateAsync<bool>(
                "() => [...document.querySelectorAll('.seg label')].every(l => l.scrollWidth <= l.clientWidth)"));
        }
    }

    // Per tile: its size and the number of lines of its text.
    private static async Task<string[]> Boxes(IPage page) =>
        await page.EvaluateAsync<string[]>(
            """
            () => [...document.querySelectorAll('.seg label')].map(l => {
              const r = l.getBoundingClientRect();
              const range = document.createRange();
              range.selectNodeContents(l);
              const lines = new Set([...range.getClientRects()].map(q => Math.round(q.top))).size;
              return `${Math.round(r.width * 10)}x${Math.round(r.height * 10)}:${lines}`;
            })
            """);
}
