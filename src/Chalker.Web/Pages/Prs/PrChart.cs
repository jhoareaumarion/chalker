using System.Globalization;
using System.Net;
using System.Text;
using Chalker.Domain;
using Microsoft.AspNetCore.Html;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Prs;

/// <summary>
/// The loads of a PR attempt over time, drawn as SVG by the server (#547, ADR 0045; no script, no library: ADR 0002). A
/// point is a set (hollow for a warm-up, yellow for the target), the gap between two points the rest; the dashed line is the
/// PR or the estimate; the effort zones of ADR 0021 for the reps attempted are the faint bands behind. The legend is
/// <see cref="Legend"/>.
/// </summary>
internal static class PrChart
{
    private const double Left = 34, Right = 310, Top = 18, Bottom = 170, Span = 272;

    /// <summary>The minutes a set of that many reps takes: the time between two points is that, then the rest.</summary>
    private static double Minutes(PrSet set) => 0.5 + 0.05 * (set.Reps - 1);

    /// <summary>The minute each set starts at, from 0.</summary>
    public static IReadOnlyList<double> Starts(IReadOnlyList<PrSet> sets)
    {
        var starts = new List<double>();
        var at = 0.0;
        foreach (var set in sets)
        {
            starts.Add(at);
            at += Minutes(set) + set.RestSeconds / 60.0;
        }

        return starts;
    }

    public static IHtmlContent Render(PrAttempt attempt, string lift, IStringLocalizer<Resources.Prs> t)
    {
        var sets = attempt.Sets;
        var starts = Starts(sets);
        var last = Math.Max(starts[^1], 1.0);
        var loads = sets.Select(s => (double)s.LoadKg).ToList();
        if (attempt.ReferenceKg is { } reference)
        {
            loads.Add((double)reference);
        }

        var low = Math.Floor((loads.Min() - 5) / 10) * 10;
        var high = Math.Ceiling((loads.Max() + 10) / 10) * 10;
        var tick = high - low <= 90 ? 10 : high - low <= 200 ? 20 : 50;
        double X(double minutes) => Left + minutes / last * Span;
        double Y(double kg) => Bottom - (kg - low) / (high - low) * (Bottom - Top);

        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"""<svg class="load-chart" viewBox="0 0 320 200" role="img" aria-label="{Attr(Description(attempt, lift, t))}">""");
        if (attempt.Max is { } max)
        {
            Zones(svg, attempt.Reps, max, low, high, Y);
        }

        for (var kg = low; kg <= high; kg += tick)
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<line class="lc-grid" x1="{Left}" x2="{Right}" y1="{N(Y(kg))}" y2="{N(Y(kg))}"/><text class="lc-tick" x="28" y="{N(Y(kg) + 4)}" text-anchor="end">{kg}</text>""");
        }

        var step = last <= 7 ? 1 : 5;
        for (var minute = 0; minute <= last; minute += step)
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<text class="lc-tick" x="{N(X(minute))}" y="186" text-anchor="middle">{minute}</text>""");
        }

        svg.Append(CultureInfo.InvariantCulture, $"""<text class="lc-tick" x="{Right}" y="198" text-anchor="end">{Attr(t["Chart.Minutes"].Value)}</text><text class="lc-tick" x="28" y="10" text-anchor="end">{Attr(t["Chart.Kg"].Value)}</text>""");

        if (attempt.ReferenceKg is { } line)
        {
            var key = ReferenceKey(attempt);
            svg.Append(CultureInfo.InvariantCulture, $"""<line class="lc-pr" x1="{Left}" x2="{Right}" y1="{N(Y((double)line))}" y2="{N(Y((double)line))}"/><text class="lc-label" x="38" y="{N(Math.Max(Y((double)line) - 6, 12))}">{Attr(t[key, Kg(line)].Value)}</text>""");
        }

        // The line is solid up to the target and dashed after it; a first-PR search is dashed throughout, as an example.
        var solid = Enumerable.Range(0, sets.Count).Where(i => attempt.Basis != PrBasis.FirstPr && sets[i].Kind is PrSetKind.Warmup or PrSetKind.Attempt or PrSetKind.Target).ToList();
        if (solid.Count > 1)
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<polyline class="lc-line" points="{Points(solid, starts, loads, X, Y)}"/>""");
        }

        var open = Enumerable.Range(0, sets.Count).Where(i => attempt.Basis == PrBasis.FirstPr || i >= (solid.Count > 0 ? solid[^1] : 0)).ToList();
        if (open.Count > 1 && (attempt.Basis == PrBasis.FirstPr || sets[^1].Kind == PrSetKind.Extra))
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<polyline class="lc-line lc-line-open" points="{Points(open, starts, loads, X, Y)}"/>""");
        }

        for (var i = 0; i < sets.Count; i++)
        {
            var set = sets[i];
            var example = set.Kind is PrSetKind.Example || attempt.Basis == PrBasis.FirstPr && set.Kind == PrSetKind.Attempt;
            var (css, radius) = example || set.Kind == PrSetKind.Extra ? ("lc-pt lc-pt-warmup lc-pt-open", 4.5)
                : set.Kind switch { PrSetKind.Warmup => ("lc-pt lc-pt-warmup", 4.5), PrSetKind.Target => ("lc-pt lc-target", 6), _ => ("lc-pt", 4.5) };
            var name = example ? "Example" : set.Kind.ToString();
            var title = t["Chart.Point", set.Reps, Kg(set.LoadKg), t["Chart.Kind." + name].Value, starts[i].ToString("0.#", CultureInfo.CurrentCulture)].Value;
            svg.Append(CultureInfo.InvariantCulture, $"""<circle class="{css}" cx="{N(X(starts[i]))}" cy="{N(Y((double)set.LoadKg))}" r="{radius}"><title>{Attr(title)}</title></circle>""");
        }

        var at = Enumerable.Range(0, sets.Count).Cast<int?>().FirstOrDefault(i => sets[i!.Value].Kind == PrSetKind.Target);
        if (attempt.Basis != PrBasis.FirstPr && attempt.TargetKg is { } target && at is { } index)
        {
            svg.Append(CultureInfo.InvariantCulture, $"""<text class="lc-label lc-label-target" x="{N(X(starts[index]) + 6)}" y="{N(Math.Max(Y((double)sets[index].LoadKg) - 22, 12))}" text-anchor="end">{Attr(t["Chart.Target", Kg(target)].Value)}</text>""");
        }

        svg.Append("</svg>");
        return new HtmlString(svg.ToString());
    }

    /// <summary>The legend under the chart: one key per kind of point the chart draws.</summary>
    public static IHtmlContent Legend(PrAttempt attempt, IStringLocalizer<Resources.Prs> t)
    {
        static string Key(string content) => $"""<svg class="lc-key" viewBox="0 0 16 16" aria-hidden="true" focusable="false">{content}</svg>""";
        const string Warmup = """<circle class="lc-pt lc-pt-warmup" cx="8" cy="8" r="4.5"/>""";
        var items = new List<(string Key, string Text)> { (Key(Warmup), t["Chart.Legend.Warmup"].Value) };
        if (attempt.Basis == PrBasis.FirstPr)
        {
            items.Add((Key("""<circle class="lc-pt lc-pt-warmup lc-pt-open" cx="8" cy="8" r="4.5"/>"""), t["Chart.Legend.Example"].Value));
        }
        else
        {
            items.Add((Key("""<circle class="lc-pt" cx="8" cy="8" r="4.5"/>"""), t["Chart.Legend.Work"].Value));
            // The Force part of a Renfo for a lift PR has no target and nothing extra (ADR 0046).
            if (attempt.TargetKg is not null)
            {
                items.Add((Key("""<circle class="lc-pt lc-target" cx="8" cy="8" r="5.5"/>"""), t["Chart.Legend.Target"].Value));
            }

            if (attempt.Basis == PrBasis.Estimate && attempt.Sets.Any(s => s.Kind == PrSetKind.Extra))
            {
                items.Add((Key("""<circle class="lc-pt lc-pt-warmup lc-pt-open" cx="8" cy="8" r="4.5"/>"""), t["Chart.Legend.Extra"].Value));
            }

            items.Add((Key("""<line class="lc-pr" x1="0" x2="16" y1="8" y2="8"/>"""), t[attempt.Basis switch { PrBasis.Record => "Chart.Legend.Pr", PrBasis.Start => "Chart.Legend.Start", _ => "Chart.Legend.Estimate" }].Value));
        }

        return new HtmlString("<ul class=\"lc-legend\">" + string.Concat(items.Select(i => $"<li>{i.Key}{WebUtility.HtmlEncode(i.Text)}</li>")) + "</ul>");
    }

    /// <summary>The zones of ADR 0021 for sets of <paramref name="reps"/> against the 1RM, as bands from the lowest load drawn to the highest.</summary>
    private static void Zones(StringBuilder svg, int reps, OneRepMax max, double low, double high, Func<double, double> y)
    {
        const double Sample = 0.25;
        EffortZone? run = null;
        double from = low;
        void Close(double to)
        {
            if (run is { } zone && to > from)
            {
                var css = zone switch { EffortZone.InReserve => "lc-effort-reserve", EffortZone.NearMax => "lc-effort-near", _ => "lc-effort-beyond" };
                svg.Append(CultureInfo.InvariantCulture, $"""<rect class="lc-zone {css}" x="{Left}" y="{N(y(to))}" width="{Right - Left}" height="{N(y(from) - y(to))}"/>""");
            }
        }

        for (var kg = low; kg <= high; kg += Sample)
        {
            var zone = SetEffort.Zone(reps, (decimal)Math.Max(kg, 0.25), max);
            if (zone != run)
            {
                Close(kg - Sample / 2);
                (run, from) = (zone, Math.Max(kg - Sample / 2, low));
            }
        }

        Close(high);
    }

    private static string Points(IEnumerable<int> indexes, IReadOnlyList<double> starts, List<double> loads, Func<double, double> x, Func<double, double> y) =>
        string.Join(' ', indexes.Select(i => string.Create(CultureInfo.InvariantCulture, $"{N(x(starts[i]))},{N(y(loads[i]))}")));

    private static string Description(PrAttempt attempt, string lift, IStringLocalizer<Resources.Prs> t)
    {
        var sets = string.Join(", ", attempt.Sets.Select(s => $"{s.Reps} × {Kg(s.LoadKg)} kg"));
        var reference = attempt.ReferenceKg is { } kg ? " " + t[attempt.Basis == PrBasis.Start ? "Chart.Start.Description" : ReferenceKey(attempt), Kg(kg)].Value + "." : "";
        return t["Chart.Description", lift, sets].Value + reference;
    }

    /// <summary>What the line of the reference is called: the PR, an estimate, or the starting base of a Renfo for a lift without a record (#681).</summary>
    private static string ReferenceKey(PrAttempt attempt) => attempt.Basis switch { PrBasis.Record => "Chart.Pr", PrBasis.Start => "Chart.Start", _ => "Chart.Estimate" };

    private static string Kg(decimal kg) => kg.ToString("0.##", CultureInfo.CurrentCulture);

    private static string Kg(double kg) => kg.ToString("0.##", CultureInfo.CurrentCulture);

    /// <summary>A coordinate, with a point and one decimal, as SVG reads them whatever the culture.</summary>
    private static string N(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    private static string Attr(string text) => WebUtility.HtmlEncode(text);
}
