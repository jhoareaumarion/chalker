using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>One set of a movement line as its summary reads it, as typed.</summary>
internal sealed record SummarySet(string? Reps, string? Value, string? Unit, bool Pair);

/// <summary>
/// What a folded movement line says of its sets (#173), such as "4 × 12 · 25 kg" or "10-8-6 · 40 à 60 kg".
/// session-form.js writes the same text while the athlete types: change both together.
/// </summary>
internal static class LineSummary
{
    /// <summary>Above this many sets of different reps, the line counts them.</summary>
    private const int MaxListed = 6;

    public static string Of(IReadOnlyList<SummarySet> sets, bool takesReps, IStringLocalizer text) =>
        string.Join(" · ", new[] { Reps(sets, takesReps, text), Quantities(sets, text) }.Where(t => t.Length > 0));

    private static string Reps(IReadOnlyList<SummarySet> sets, bool takesReps, IStringLocalizer text)
    {
        var reps = sets.Select(s => s.Reps?.Trim() ?? "").ToList();
        if (takesReps && reps.All(r => r.Length > 0))
        {
            if (reps.Distinct().Count() == 1)
            {
                return sets.Count == 1 ? text["Movements.Summary.Reps", reps[0]] : string.Create(CultureInfo.InvariantCulture, $"{sets.Count} × {reps[0]}");
            }

            if (sets.Count <= MaxListed)
            {
                return string.Join("-", reps);
            }
        }

        return sets.Count == 1 ? "" : text["Movements.Summary.Sets", sets.Count];
    }

    private static string Quantities(IReadOnlyList<SummarySet> sets, IStringLocalizer text)
    {
        var filled = sets.Where(s => !string.IsNullOrWhiteSpace(s.Value)).Select(s => s with { Value = s.Value!.Trim() }).ToList();
        if (filled.Count == 0)
        {
            return "";
        }

        static string Shown(SummarySet set, string value) => $"{(set.Pair ? "2 × " : "")}{value} {set.Unit}".TrimEnd();

        var values = filled.Select(s => s.Value!).Distinct().ToList();
        var numbers = values.Select(PartForm.ParseNumber).ToList();
        if (values.Count > 1 && filled.Select(s => (s.Unit, s.Pair)).Distinct().Count() == 1 && numbers.All(n => n is not null))
        {
            return Shown(filled[0], text["Movements.Summary.Range", PartForm.Number(numbers.Min()!.Value), PartForm.Number(numbers.Max()!.Value)]);
        }

        return string.Join(" · ", filled.Select(s => Shown(s, s.Value!)).Distinct());
    }
}
