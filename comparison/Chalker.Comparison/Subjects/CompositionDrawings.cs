using Chalker.Web.Pages.Profile;

namespace Chalker.Comparison.Subjects;

/// <summary>The masses of the scale over 90 days, all on the same scale: <see cref="CompositionChart"/>.</summary>
internal sealed class CompositionDrawings : Subject
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("Three kilos at least", Today, [(80, 11.9m), (40, 12.1m), (0, 12m)]);
        yield return Of("Masses that change as little as each other", Today, [(80, 11.9m), (0, 12.4m)], [(80, 59.48m), (3, 60.02m)]);
        yield return Of("The scale of the one that changes most", Today, [(80, 11.9m), (0, 12.4m)], [(80, 55m), (3, 60.02m)]);
        yield return Of("On whole kilos", Today, [(80, 12m), (0, 15m)]);
        yield return Of("The highest over the first scale", Today, [(80, 12.9m), (0, 15.9m)]);
        yield return Of("The lowest under the centre", Today, [(80, 10.1m), (40, 12.95m), (0, 12.9m)]);

        // By 1 kg until 6, by 2 until 12, by 5 until 30, then by 10.
        foreach (var high in new[] { 56m, 56.1m, 57m, 62m, 62.1m, 80m, 80.1m, 95m })
        {
            yield return Of($"From 50 to {high.ToString(System.Globalization.CultureInfo.InvariantCulture)} kg", Today, [(80, 50m), (0, high)]);
        }

        yield return Of("Low values between two lines of 5", Today, [(80, 52m), (0, 68.5m)]);
        yield return Of("The window starts on the first of a month", new(2026, 12, 29), [(80, 11.9m), (0, 12.4m)]);
        yield return Of("The window starts on the second of a month", new(2026, 12, 30), [(80, 11.9m), (0, 12.4m)]);
        yield return Of("Today is the first of a month", new(2027, 1, 1), [(80, 11.9m), (0, 12.4m)]);
        yield return Of("One of the masses has no value", Today, [], [(80, 11.9m), (0, 16.4m)]);
        yield return new("No mass", new { series = Array.Empty<object>(), today = Today }, () => new { scale = Scale([]), charts = Array.Empty<object>() });
    }

    private static object Scale(MassPoint[][] series)
    {
        var (span, step) = CompositionChart.Scale(series);
        return new { span, step };
    }

    private static Case Of(string name, DateOnly today, params (int DaysAgo, decimal Kg)[][] masses)
    {
        MassPoint[][] series = [.. masses.Select(m => m.Select(p => new MassPoint(today.AddDays(-p.DaysAgo).ToDateTime(new TimeOnly(6, 42, 10).AddMinutes(37 * p.DaysAgo)), p.Kg)).ToArray())];
        return new(name, new { series = series.Select(m => m.Select(p => new { at = p.At.ToString("s"), p.Kg })), today }, () => new
        {
            scale = Scale(series),
            charts = series.Where(m => m.Length > 0).Select(m => Drawing.Of(CompositionChart.Render(m, today, CompositionChart.Scale(series), "Mass", "Latest"))),
        });
    }
}
