using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

// What the tests of the first-party script share. Playwright takes functions only: the Content-Security-Policy
// refuses an evaluated string.
internal static class Script
{
    /// <summary>The address of the page of a session, where saving one leads (#558).</summary>
    public static readonly System.Text.RegularExpressions.Regex SessionPage = new("/sessions/[0-9a-f-]{36}$");

    /// <summary>Opens a new session with one AMRAP part and the movement picker open.</summary>
    public static async Task OpenPicker(IPage page)
    {
        await page.Visit("/sessions/new");
        await page.GetByRole(AriaRole.Radio, new() { Name = "AMRAP" }).CheckAsync();
        await page.Locator("#p1-mv-open").ClickAsync();
    }

    /// <summary>
    /// Does what makes htmx replace a region, and waits until it has settled: the script wires the new region only
    /// then, after it is already on screen.
    /// </summary>
    public static async Task Swap(IPage page, Func<Task> act)
    {
        await page.EvaluateAsync("() => { window.swapped = new Promise((done) => document.addEventListener('htmx:afterSettle', done, { once: true })); }");
        await act();
        await page.EvaluateAsync("() => window.swapped").WaitAsync(TimeSpan.FromSeconds(20));
    }

    /// <summary>Finds a movement in the open picker, whose groups are folded, and ticks it.</summary>
    public static async Task Tick(IPage page, string name)
    {
        await page.Locator("#p1-q").FillAsync(name);
        await page.Locator($"input[data-name='{name}']").CheckAsync();
    }

    /// <summary>Saves a free-form session dated that many days ago, by posting the form from the page.</summary>
    public static async Task Log(IPage page, DateOnly date, string description)
    {
        var status = await page.EvaluateAsync<int>(
            """
            async ([date, description]) => {
              const form = new DOMParser().parseFromString(await (await fetch('/sessions/new')).text(), 'text/html');
              const body = new URLSearchParams({
                __RequestVerificationToken: form.querySelector('input[name=__RequestVerificationToken]').value,
                Date: date,
                'Parts[0].Type': 'free_form',
                'Parts[0].Description': description,
              });
              const response = await fetch('/sessions/new', { method: 'POST', body });
              return response.redirected ? response.status : 0;
            }
            """,
            new[] { date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), description });
        Assert.Equal(200, status);
    }
}
