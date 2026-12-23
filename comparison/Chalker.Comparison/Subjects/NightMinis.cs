using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>The charts of the card before a session: <see cref="NightMini"/>.</summary>
internal sealed class NightMinis : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        foreach (var (value, low, high) in new[] { (58.2, 52.4, 64.9), (40, 52.4, 64.9), (60, 53.5, 64.9), (0, 0, 0), (90, 52.4, 64.9), (0.5, 0.4, 0.6), (50, 50, 50), (100.0 / 9, 20, 30) })
        {
            yield return new($"{value.ToString("0.0", CultureInfo.InvariantCulture)} against {low.ToString("0.0", CultureInfo.InvariantCulture)} to {high.ToString("0.0", CultureInfo.InvariantCulture)}", new { value, low, high }, () => Drawing.Of(NightMini.Band(value, low, high, "Band")));
        }

        // In minutes from noon: 600 is 22:00, 1320 is 10:00.
        yield return Of("A usual week", [(655, 1110), (700, 1125), (590, 1080), (720, 1190), (610, 1050), (640, 1130), (671, 1137)], 660, 1120);
        yield return Of("Nights missing", [null, (700, 1125), null, null, (610, 1050), (640, 1130), (671, 1137)], 660, 1120);
        yield return Of("Without the last night", [(655, 1110), null, null, null, null, null, null], 660, 1120);
        yield return Of("Out of the clock, before and after", [(500, 1400), (599, 1321), (600, 1320), (300, 580), (1330, 1500), (900, 900), (420, 1441)], 540, 1380);
    }

    private static Case Of(string name, (int Bed, int Wake)?[] spans, int usualBed, int usualWake)
    {
        var night = new LastNight(27000, 27000, false, [.. spans.Select((s, i) => s is { } span ? new NightSpan(MadeUpNights.Today.AddDays(i - 6), span.Bed, span.Wake) : null)], usualBed, usualWake);
        return new(name, new { night }, () => Drawing.Of(NightMini.Bars(night, minutes => $"[{minutes}]", "Bars")));
    }
}
