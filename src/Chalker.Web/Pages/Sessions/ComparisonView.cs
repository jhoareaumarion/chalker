using System.Globalization;
using Chalker.Domain;
using Microsoft.AspNetCore.Html;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>The difference chip of a comparison row: green and upward when <paramref name="Better"/>, else neutral and downward (#9).</summary>
internal sealed record ComparisonChip(bool Better, string Text, bool Normal);

/// <summary>
/// One result of the comparison card: its value and date, <paramref name="Extra"/> (the total reps of an AMRAP, « terminé »),
/// its « modifié » tag with the lines it changes, and its difference with the attempt shown. <paramref name="Gap"/> says why
/// there is no figure when a finished For Time is set against a capped one, or reps missing against reps done.
/// </summary>
internal sealed record ComparisonRow(string Label, string Value, string Date, string? Extra, bool Modified, IReadOnlyList<IHtmlContent> Changes, ComparisonChip? Chip, string? Gap);

/// <summary>The « Comparaison » card of an attempt's page (#9, ADR 0047): a sentence, then the result, the previous attempt and the best.</summary>
internal sealed record ComparisonView(string Verdict, bool IsNewBest, IReadOnlyList<ComparisonRow> Rows, IReadOnlyList<string> Notes, string HistoryUrl, string Name, Guid PartId)
{
    /// <summary>The route of « Précédents résultats » of a benchmark; <paramref name="from"/> is the session whose page leads back.</summary>
    public static string HistoryOf(string key, Guid from) => $"/sessions/benchmarks/{key}/history?from={from}";

    /// <summary>
    /// The card of <paramref name="result"/>, an attempt of <paramref name="benchmark"/> (the athlete's own attempts are in
    /// <paramref name="all"/>, to tell which other versions they have done). Whether an attempt is modified is derived from the
    /// athlete's current <paramref name="loads"/>, as everywhere (#616).
    /// </summary>
    public static ComparisonView Of(BenchmarkComparison.Result result, IReadOnlyList<BenchmarkComparison.Attempt> all, Benchmark benchmark, Sex? loads, PartText text, IStringLocalizer<Resources.Sessions> s, Guid sessionId)
    {
        var version = benchmark.Version(result.Attempt.Level);
        var name = text.BenchmarkName(benchmark, version);
        var part = result.Attempt.Part;
        var capped = (result.VsPrevious?.Capped ?? CappedSide.None) != CappedSide.None || (result.VsBest?.Capped ?? CappedSide.None) != CappedSide.None;
        var notes = new List<string>();

        IReadOnlyList<PrescriptionDifference> Differences(SessionPart p) => BenchmarkPrescription.Differences(p, version, loads);
        var thisModified = Differences(part).Count > 0;

        ComparisonRow Row(string label, BenchmarkComparison.Attempt attempt, BenchmarkComparison.Difference? difference, string gap, bool isThis = false)
        {
            var differences = Differences(attempt.Part);
            var changes = isThis ? [] : Changes(attempt.Part, differences, version, text, s);
            return new(label, Value(attempt.Part, text, s), Date(attempt.On, result.Attempt.On), Extra(attempt.Part, capped, s), differences.Count > 0, changes, Chip(difference, s), difference is { Capped: not CappedSide.None } d ? s[d.Capped == CappedSide.Unlike ? "Cmp.Gap.Unlike" : gap + (d.Capped == CappedSide.Other ? ".Capped" : ".Finished")].Value : null);
        }

        var rows = new List<ComparisonRow> { Row(s["Cmp.This"].Value, result.Attempt, null, "", isThis: true) };
        if (result.Previous is { } previous)
        {
            rows.Add(Row(s["Cmp.Previous"].Value, previous, result.VsPrevious, "Cmp.Gap.Previous"));
        }

        if (result.Best is { } best)
        {
            rows.Add(Row(s[result.IsNewBest ? "Cmp.BestBefore" : "Cmp.Best"].Value, best, result.VsBest, "Cmp.Gap.Best"));
        }

        string verdict;
        if (result.IsFirst)
        {
            verdict = s["Cmp.Verdict.First", name].Value;
            if (all.Where(a => a.Key == result.Attempt.Key && a.Level != result.Attempt.Level).MaxBy(a => (a.On, a.At, a.Position)) is { } other)
            {
                notes.Add(s["Cmp.OtherVersion", s["Benchmark.Level." + BenchmarkCatalogue.Code(other.Level)].Value].Value);
            }
        }
        else
        {
            var vs = result.VsPrevious!;
            var stem = s[vs.Capped == CappedSide.Unlike ? "Cmp.Verdict.Unlike" : vs.Sign > 0 ? "Cmp.Verdict.Better" : vs.Sign < 0 ? "Cmp.Verdict.Worse" : "Cmp.Verdict.Equal"].Value;
            var tail = vs.Capped == CappedSide.Other ? s["Cmp.Verdict.Finished"].Value
                : vs.Capped == CappedSide.This ? s["Cmp.Verdict.Capped"].Value
                : result.IsNewBest ? s["Cmp.Verdict.NewBest", name].Value
                : vs.Normal && vs.Sign != 0 ? s["Cmp.Verdict.Normal"].Value
                : "";
            verdict = stem + tail + ".";
            if (!result.IsNewBest && result.Best is { } kept && Differences(kept.Part).Count > 0)
            {
                verdict += " " + s["Cmp.Verdict.BestModified"].Value;
            }
        }

        if (rows.Any(r => r.Chip is { Normal: true }))
        {
            notes.Add(s["Cmp.Normal", BenchmarkComparison.NormalVariationPercent].Value + (result.IsNewBest && result.VsBest is { Normal: true } ? " " + s["Cmp.Normal.Best"].Value : ""));
        }

        if (part is AmrapPart amrap && BenchmarkComparison.RoundReps(amrap) is > 0 and var round)
        {
            notes.Insert(0, s["Cmp.Amrap", benchmark.Name, round].Value);
        }

        if (thisModified)
        {
            notes.Add(s["Cmp.ThisModified"].Value);
        }

        return new(verdict, result.IsNewBest, rows, notes, HistoryOf(benchmark.Key, sessionId), name, part.Id);
    }

    private static string Date(DateOnly on, DateOnly of) =>
        on.ToString(on.Year == of.Year ? "d MMM" : "d MMM yyyy", CultureInfo.CurrentCulture);

    /// <summary>"4:31"; "Cap 15:00 · 15 reps manquantes", or "· 72 reps faites", for a For Time that hit its cap; the score of an AMRAP or an EMOM.</summary>
    private static string Value(SessionPart part, PartText text, IStringLocalizer<Resources.Sessions> s) =>
        part is ForTimePart { TimeSeconds: null, TimeCapSeconds: { } cap } forTime
            ? s["Cmp.Capped", PartText.Duration(cap), forTime.RepsMissing is { } missing
                ? s[missing == 1 ? "Cmp.Missing.One" : "Cmp.Missing.Other", missing].Value
                : s[forTime.RepsAtCap == 1 ? "Cmp.Done.One" : "Cmp.Done.Other", forTime.RepsAtCap ?? 0].Value].Value
            : text.Score(part) ?? "";

    private static string? Extra(SessionPart part, bool capped, IStringLocalizer<Resources.Sessions> s) => part switch
    {
        AmrapPart amrap when BenchmarkComparison.RoundReps(amrap) > 0 => s[BenchmarkComparison.TotalReps(amrap) == 1 ? "Score.Reps.One" : "Score.Reps.Other", BenchmarkComparison.TotalReps(amrap)].Value,
        ForTimePart { TimeSeconds: not null } when capped => s["Cmp.Finished"].Value,
        _ => null,
    };

    private static ComparisonChip? Chip(BenchmarkComparison.Difference? difference, IStringLocalizer<Resources.Sessions> s)
    {
        if (difference is not { Sign: not 0, Amount: { } amount })
        {
            return null;
        }

        var sign = amount < 0 ? "−" : "+";
        var one = Math.Abs(amount) == 1;
        var figure = $"{sign}{Math.Abs(amount).ToString(CultureInfo.CurrentCulture)} " + s[difference.Unit switch
        {
            DifferenceUnit.Seconds => "Cmp.Unit.Seconds",
            DifferenceUnit.RepsMissing => one ? "Cmp.Unit.RepMissing" : "Cmp.Unit.RepsMissing",
            _ => one ? "Cmp.Unit.Rep" : "Cmp.Unit.Reps",
        }].Value;
        if (difference.Percent is { } percent)
        {
            figure += $" · {(percent < 0 ? "−" : "+")}{Math.Abs(percent).ToString("0.0", CultureInfo.CurrentCulture)} %";
        }

        return new(difference.Sign > 0, figure, difference.Normal);
    }

    /// <summary>The lines of a modified attempt that it changes, highlighted with what was prescribed, as its card shows them.</summary>
    private static List<IHtmlContent> Changes(SessionPart part, IReadOnlyList<PrescriptionDifference> differences, BenchmarkVersion version, PartText text, IStringLocalizer<Resources.Sessions> s)
    {
        var shown = new List<IHtmlContent>();
        var lines = part.Lines().Where(sets => sets[0].Movement is not null).ToList();
        foreach (var at in differences.Where(d => d.Line >= 0 && d.Change != PrescriptionChange.LineRemoved).Select(d => d.Line).Distinct().Order())
        {
            if (at < lines.Count)
            {
                shown.Add(text.MarkedLine(text.Line(part, lines[at]), lines[at], differences.Where(d => d.Line == at), at < version.Lines.Count ? version.Lines[at] : null));
            }
        }

        foreach (var removed in differences.Where(d => d.Change == PrescriptionChange.LineRemoved))
        {
            shown.Add(new HtmlString("<span class=\"was\">" + System.Net.WebUtility.HtmlEncode(s["Was.One", removed.Movement ?? ""].Value) + "</span>"));
        }

        return shown;
    }
}
