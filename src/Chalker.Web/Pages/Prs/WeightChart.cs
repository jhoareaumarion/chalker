using System.Globalization;
using System.Net;
using System.Text;
using Chalker.Domain;
using Microsoft.AspNetCore.Html;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Prs;

/// <summary>
/// The athlete's weight over time, the 7-day mean of <see cref="WeightOfDay"/>, drawn as SVG by the server under the
/// records of a lift (#890, ADR 0059; no script: ADR 0002) and under the cards of « Progrès » (#893), in the style of <see cref="PrChart"/>: one neutral line, broken
/// where days have no weight, and a hollow dot for each point given. No colour, no target, no judgement.
/// </summary>
internal static class WeightChart
{
    private const double Left = 26, Right = 272, Top = 12, Bottom = 116;

    /// <param name="points">The dots: their day, weight and title.</param>
    /// <param name="descriptionKey">
    /// The text of the chart for screen readers. It is given the first and last days, the lowest and highest weights,
    /// then the first and last weights.
    /// </param>
    public static IHtmlContent Render(IReadOnlyList<(DateOnly Day, decimal Kg)> curve, IReadOnlyList<(DateOnly Day, decimal WeightKg, string Title)> points, IStringLocalizer<Resources.Prs> t, string dateFormat, string descriptionKey = "Weight.Chart.Description")
    {
        var culture = CultureInfo.CurrentCulture;
        var (from, to) = (curve[0].Day, curve[^1].Day);
        var span = Math.Max(to.DayNumber - from.DayNumber, 1);
        var kgs = curve.Select(c => (double)c.Kg).ToList();
        var (min, max) = (kgs.Min(), kgs.Max());
        // Two kilos a line, four kilos at least: the small swings of a week do not fill the height.
        var low = Math.Floor(min / 2) * 2;
        var high = Math.Max(Math.Ceiling(max / 2) * 2, low + 4);
        double X(DateOnly day) => Left + (day.DayNumber - from.DayNumber) / (double)span * (Right - Left);
        double Y(double kg) => Bottom - (kg - low) / (high - low) * (Bottom - Top);

        var label = t[descriptionKey, from.ToString(dateFormat, culture), to.ToString(dateFormat, culture), Kg(min), Kg(max), Kg(kgs[0]), Kg(kgs[^1])].Value;
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"""<svg class="load-chart" viewBox="0 0 280 136" role="img" aria-label="{Attr(label)}">""");
        for (var kg = low; kg <= high; kg += 2)
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<line class="lc-grid" x1="{Left}" x2="{Right}" y1="{N(Y(kg))}" y2="{N(Y(kg))}"/><text class="lc-tick" x="20" y="{N(Y(kg) + 4)}" text-anchor="end">{kg}</text>""");
        }

        foreach (var (month, withYear) in Months(from, to))
        {
            var text = month.ToString(withYear ? "MMM yyyy" : "MMM", culture);
            svg.Append(CultureInfo.InvariantCulture, $"""<text class="lc-tick" x="{N(X(month))}" y="133" text-anchor="middle">{Attr(text)}</text>""");
        }

        // A line for each run of days that have a weight.
        var run = new List<string>();
        DateOnly? previous = null;
        foreach (var (day, kg) in curve)
        {
            if (previous is { } p && day.DayNumber - p.DayNumber > 1)
            {
                Line(svg, run);
            }

            run.Add($"{N(X(day))},{N(Y((double)kg))}");
            previous = day;
        }

        Line(svg, run);
        foreach (var (day, weight, title) in points)
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<circle class="lc-pt-warmup" cx="{N(X(day))}" cy="{N(Y((double)weight))}" r="3.5"><title>{Attr(title)}</title></circle>""");
        }

        svg.Append("</svg>");
        return new HtmlString(svg.ToString());
    }

    /// <summary>
    /// The first days of the months labelled under the chart: at most four, evenly stepped, with the year on January
    /// and on the first one.
    /// </summary>
    public static IEnumerable<(DateOnly Month, bool WithYear)> Months(DateOnly from, DateOnly to)
    {
        var first = new DateOnly(from.Year, from.Month, 1).AddMonths(from.Day == 1 ? 0 : 1);
        var count = ((to.Year - first.Year) * 12) + to.Month - first.Month + 1;
        // Every 1, 2, 3, 6 or 12 months, on months that divide the year evenly; past four years, every few Januaries.
        var step = Steps.FirstOrDefault(s => count <= s * 4, 12 * (int)Math.Ceiling(count / 48.0));
        var labelled = false;
        for (var month = first; month <= to; month = month.AddMonths(1))
        {
            var shown = step <= 12 ? (month.Month - 1) % step == 0 : month.Month == 1 && month.Year % (step / 12) == 0;
            if (shown)
            {
                yield return (month, !labelled || month.Month == 1);
                labelled = true;
            }
        }
    }

    private static readonly int[] Steps = [1, 2, 3, 6, 12];

    private static void Line(StringBuilder svg, List<string> run)
    {
        if (run.Count > 1)
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<polyline class="lc-line" points="{string.Join(' ', run)}"/>""");
        }

        run.Clear();
    }

    private static string Kg(double kg) => kg.ToString("0.0", CultureInfo.CurrentCulture);

    private static string N(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    private static string Attr(string text) => WebUtility.HtmlEncode(text);
}
