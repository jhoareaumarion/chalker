using Microsoft.Playwright;

namespace Chalker.E2E.Tests;

/// <summary>Touch input through the browser's protocol: Playwright has no swipe, and a mouse does not scroll a row.</summary>
public static class Touch
{
    public static async Task<ICDPSession> Start(IPage page)
    {
        var touch = await page.Context.NewCDPSessionAsync(page);
        await touch.SendAsync("Emulation.setTouchEmulationEnabled", new Dictionary<string, object> { ["enabled"] = true });
        return touch;
    }

    public static async Task Swipe(ICDPSession touch, double fromX, double fromY, double toX, double toY)
    {
        await Send(touch, "touchStart", fromX, fromY);
        for (var step = 1; step <= 10; step++)
        {
            await Send(touch, "touchMove", fromX + ((toX - fromX) * step / 10), fromY + ((toY - fromY) * step / 10));
            await Task.Delay(15);
        }

        await End(touch);
        // The row glides on after the finger leaves.
        await Task.Delay(400);
    }

    public static async Task Tap(ICDPSession touch, double x, double y)
    {
        await Send(touch, "touchStart", x, y);
        await End(touch);
    }

    /// <summary>Swipes a row to the left from a point of it and says whether it moved.</summary>
    public static async Task<bool> SwipeRowLeft(ICDPSession touch, ILocator row)
    {
        await Center(row);
        var box = (await row.BoundingBoxAsync())!;
        var before = await row.EvaluateAsync<double>("e => e.scrollLeft");
        // Started on the row's right half, in the tile's upper part, away from any field.
        var (x, y) = (box.X + (box.Width * 0.8), box.Y + 8);
        await Swipe(touch, x, y, x - 150, y);
        return await row.EvaluateAsync<double>("e => e.scrollLeft") > before + 50;
    }

    /// <summary>Scrolls the row to the middle of the screen, clear of the sticky calendar and the bars.</summary>
    public static Task Center(ILocator row) => row.EvaluateAsync("e => e.scrollIntoView({ block: 'center' })");

    private static Task End(ICDPSession touch) =>
        touch.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object> { ["type"] = "touchEnd", ["touchPoints"] = Array.Empty<object>() });

    private static Task Send(ICDPSession touch, string type, double x, double y) =>
        touch.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object>
        {
            ["type"] = type,
            ["touchPoints"] = new[] { new { x, y } },
        });
}
