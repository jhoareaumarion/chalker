using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #497: checking a place tile (bold text and a tick) must not resize any tile, nor wrap a label differently, and no
// word of a label is ever split across lines (also with a larger system font, which many phones default to).
public sealed class PlaceTilesTests(PostgresServer postgres)
{
    [Fact]
    public async Task Checking_a_place_tile_resizes_no_tile_and_breaks_no_word()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        foreach (var (width, fontPercent) in new[] { (320, 100), (360, 100), (412, 100), (768, 100), (320, 125), (360, 125), (412, 125), (768, 125) })
        {
            var size = $"{width} px, text at {fontPercent} %";
            await page.SetViewportSizeAsync(width, 800);
            await page.Visit("/skills/renfo?skillset=pulling");
            await page.EvaluateAsync($"() => document.documentElement.style.fontSize = '{fontPercent}%'");
            var radios = page.Locator(".seg .seg-item input");
            var count = await radios.CountAsync();
            Assert.True(count >= 3, size);

            var before = await Boxes(page);
            for (var i = 0; i < count; i++)
            {
                await radios.Nth(i).CheckAsync();
                var after = await Boxes(page);
                Assert.True(before.SequenceEqual(after), $"{size}, tile {i}: {string.Join(' ', before)} became {string.Join(' ', after)}");
                Assert.True(
                    await page.EvaluateAsync<bool>("() => [...document.querySelectorAll('.seg label')].every(l => l.scrollWidth <= l.clientWidth)"),
                    $"{size}, tile {i}: a label overflows.");
                var split = await SplitWords(page);
                Assert.True(split.Length == 0, $"{size}, tile {i}: split words {string.Join(' ', split)}");
            }
        }
    }

    // The words whose text spans more than one line: a Range over each word has one rectangle per line it covers.
    private static async Task<string[]> SplitWords(IPage page) =>
        await page.EvaluateAsync<string[]>(
            """
            () => {
              const split = [];
              for (const label of document.querySelectorAll('.seg label')) {
                const walker = document.createTreeWalker(label, NodeFilter.SHOW_TEXT);
                for (let node; (node = walker.nextNode());) {
                  for (const m of node.data.matchAll(/\S+/g)) {
                    const range = document.createRange();
                    range.setStart(node, m.index);
                    range.setEnd(node, m.index + m[0].length);
                    const lines = new Set([...range.getClientRects()].map(q => Math.round(q.top))).size;
                    if (lines > 1) split.push(m[0]);
                  }
                }
              }
              return split;
            }
            """);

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
