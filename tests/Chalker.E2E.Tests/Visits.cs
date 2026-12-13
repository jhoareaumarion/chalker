using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

internal static class Visits
{
    /// <summary>
    /// Opens a page, again when Chromium gave the load up because an interface of the machine changed: containers of
    /// other test runs start and stop beside this one.
    /// </summary>
    public static async Task<IResponse?> Visit(this IPage page, string url)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await page.GotoAsync(url);
            }
            catch (PlaywrightException e) when (attempt < 4 && e.Message.Contains("ERR_NETWORK_CHANGED", StringComparison.Ordinal))
            {
                await Task.Delay(500);
            }
        }
    }
}
