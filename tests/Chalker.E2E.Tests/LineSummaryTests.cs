using Chalker.Web.Tests.Infrastructure;
using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// #173, #283: a movement line's summary follows what is typed. Only the script writes it: each case is read as the
// script wrote it while typing, then again after a round trip, which the script writes again when the page comes back.
public sealed class LineSummaryTests(PostgresServer postgres)
{
    [Fact]
    public async Task The_script_writes_the_summary_while_typing_and_after_a_round_trip()
    {
        await using var phone = await Phone.Open(postgres);
        var page = phone.Page;
        await Script.OpenPicker(page);
        string[] names = ["Back squat", "Row erg", "Wall ball", "Deadlift"];
        foreach (var name in names)
        {
            await Script.Tick(page, name);
        }

        await page.Locator("#p1-pick [data-add]").ClickAsync();

        // The catalogue's order, not the order of the ticks, decides where each line goes: they are found by name.
        var lines = names.Select(name => page.Locator($"#p1-mv .mv-item[data-name='{name}']")).ToList();
        foreach (var line in lines)
        {
            if (await line.Locator(".mv-fold").GetAttributeAsync("open") is null)
            {
                await line.Locator(".mv-head").ClickAsync();
            }
        }

        await AddSets(page, lines[0], 2);
        await AddSets(page, lines[1], 1);
        await AddSets(page, lines[3], 6);

        // The same reps, loads that differ with a decimal comma: a range.
        await Fill(lines[0], ["5", "5", "5"], ["40", "62,5", "50"]);
        // A movement without reps: its sets are counted, and a quantity that is not a number makes no range.
        await Fill(lines[1], ["10", "8"], ["400", "1:30"]);
        // Reps alone.
        await lines[2].Locator(".line-reps input").FillAsync("12");
        // More than six sets of different reps are counted.
        await Fill(lines[3], ["7", "6", "5", "4", "3", "2", "1"], ["100", "100", "100", "100", "100", "100", "100"]);

        var written = await Summaries(lines);

        // Replacing a movement still makes a round trip: the server leaves the summaries empty and the script writes them
        // again from the fields it numbered.
        await lines[0].Locator(".line-menu summary").ClickAsync();
        await Script.Swap(page, () => lines[0].Locator("button[value^='mv-edit']").ClickAsync());
        await page.Locator("#p1-pick [data-act=mv-close]").ClickAsync();
        var drawn = await Summaries(lines);

        Assert.Equal(drawn, written);
        Assert.Equal("3 × 5 · 40 à 62,5 kg", written[0]);
        Assert.StartsWith("2 séries · 400 ", written[1], StringComparison.Ordinal);
        Assert.StartsWith("12 reps", written[2], StringComparison.Ordinal);
        Assert.Equal("7 séries · 100 kg", written[3]);
    }

    private static async Task<List<string?>> Summaries(List<ILocator> lines)
    {
        var summaries = new List<string?>();
        foreach (var line in lines)
        {
            summaries.Add(await line.Locator("[data-summary]").TextContentAsync());
        }

        return summaries;
    }

    private static async Task AddSets(IPage page, ILocator line, int count)
    {
        var sets = line.Locator(".line-sets > li");
        for (var i = 1; i <= count; i++)
        {
            await line.Locator("button[id$='-addset']").ClickAsync();
            await Assertions.Expect(sets).ToHaveCountAsync(i + 1);
        }
    }

    private static async Task Fill(ILocator line, string[] reps, string[] values)
    {
        var sets = line.Locator(".line-sets > li");
        for (var i = 0; i < reps.Length; i++)
        {
            var repsInput = sets.Nth(i).Locator(".line-reps input");
            if (await repsInput.CountAsync() > 0)
            {
                await repsInput.FillAsync(reps[i]);
            }

            await sets.Nth(i).Locator(".set-value input").FillAsync(values[i]);
        }
    }
}
