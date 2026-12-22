using System.Globalization;
using Chalker.Domain;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// One movement of a part as its closed card shows it (#402): the figure of the movement, its name, its sets or reps,
/// and, for a lift with a 1RM, how heavy its heaviest set is against it. A part of a benchmark adds the quantity of the line
/// (<c>Extra</c>) and marks what it changes against its version (#616). <c>Side</c>, « par bras » or « par jambe », has a
/// line of its own under the sets and reps (#995).
/// </summary>
internal sealed record MovementTile(string Name, string Scheme, SetEffortView? Effort, string? Extra = null, bool NameChanged = false, bool SchemeChanged = false, bool ExtraChanged = false, string? Side = null);

/// <summary>The tiles of a part, in the order of its movements.</summary>
internal static class MovementTiles
{
    /// <summary>The names whose figures the cards of these parts draw.</summary>
    public static IEnumerable<string> Names(IEnumerable<SessionPart> parts) => parts.SelectMany(part => part is StrengthPart strength
        ? strength.LiftIds().Select(id => PartText.LiftName(strength, id))
        : part.Movements.Where(m => m.Movement is not null).Select(m => m.Movement!.Name));

    public static IReadOnlyList<MovementTile> Of(SessionPart part, IReadOnlyDictionary<Guid, LiftMaxView> maxes, PartText text, IReadOnlyList<PrescriptionDifference>? differences = null)
    {
        if (part is StrengthPart strength)
        {
            return [.. strength.LiftIds().Select(id =>
            {
                // A failed set was not lifted (#570), unless nothing else was done.
                var groups = text.Groups(strength, id);
                var heaviest = (groups.Any(g => !g.Failed) ? groups.Where(g => !g.Failed) : groups).MaxBy(g => (g.LoadKg, g.Reps));
                var effort = maxes.TryGetValue(id, out var max) ? SetEffortView.Of(heaviest.Reps, heaviest.LoadKg, max.Max) : null;
                return new MovementTile(PartText.LiftName(strength, id), string.Create(CultureInfo.InvariantCulture, $"{heaviest.Count} × {heaviest.Reps}"), effort);
            })];
        }

        return [.. part.Lines().Where(sets => sets[0].Movement is not null).Select((sets, index) =>
        {
            var heaviest = PartText.Loaded(sets).OrderByDescending(g => g.LoadKg).ThenByDescending(g => g.Reps).Cast<(string Text, int Reps, decimal LoadKg)?>().FirstOrDefault();
            var effort = heaviest is { } set && maxes.TryGetValue(sets[0].MovementId, out var max) ? SetEffortView.Of(set.Reps, set.LoadKg, max.Max) : null;
            var scheme = sets[0].IsBuyIn ? text.BuyIn(Scheme(sets).Replace(' ', '\u00a0')) : part is AmrapPart { IsMaxReps: true } ? text.MaxReps : Scheme(sets);
            // "3 × 10", a line of a block done 3 times (#744); "3 rounds" for a movement with no reps.
            if (part.BlockRounds?[sets[0].Block] is > 1 and var rounds)
            {
                scheme = scheme.Length == 0 ? text.Block(0, rounds) : string.Create(CultureInfo.InvariantCulture, $"{rounds} × {scheme}");
            }

            if (PartText.Interval(part, sets[0]) is { } lasts)
            {
                scheme = scheme.Length == 0 ? lasts : $"{lasts} · {scheme.Replace(' ', '\u00a0')}";
            }

            if (differences is null)
            {
                return new MovementTile(sets[0].Movement!.Name, scheme, effort, Side: text.Side(part, sets));
            }

            // A line with reps shows its quantity after them; one without already has it in its scheme.
            var quantity = sets[0].Reps is not null ? sets[0].OrderedQuantities().FirstOrDefault() : null;
            var own = differences.Where(d => d.Line == index).ToList();
            var added = own.Any(d => d.Change == PrescriptionChange.LineAdded);
            var quantityChanged = own.Any(d => d.Change == PrescriptionChange.Quantity);
            return new MovementTile(
                sets[0].Movement!.Name,
                scheme,
                effort,
                quantity is null ? null : PartText.QuantityText(quantity.Value, quantity.Unit),
                added || own.Any(d => d.Change == PrescriptionChange.Movement),
                added || own.Any(d => d.Change is PrescriptionChange.Sets or PrescriptionChange.Reps) || (quantity is null && quantityChanged),
                added || (quantity is not null && quantityChanged));
        })];
    }

    /// <summary>"5 × 5" or "12", from the reps of the sets; with no reps, the first quantity ("400 m"); for a rest, its durations.</summary>
    private static string Scheme(IReadOnlyList<PartMovement> sets)
    {
        var first = sets[0];
        if (PartText.Rests(sets) is { } rests)
        {
            return rests;
        }

        var reps = sets.Select(s => s.Reps).Distinct().ToList();
        if (reps is [{ } same])
        {
            return Times(sets.Count, same);
        }

        if (reps.All(r => r is not null) && sets.Count <= 4)
        {
            return string.Join("-", sets.Select(s => s.Reps));
        }

        var quantity = first.OrderedQuantities().FirstOrDefault();
        var shown = quantity is null ? "" : PartText.QuantityText(quantity.Value, quantity.Unit);
        // A time with its load (#746): the time, then the load.
        if (first.OrderedQuantities().ToList() is [var one, var two] && one.Unit == QuantityUnit.Kg && two.Unit is QuantityUnit.Second or QuantityUnit.Minute)
        {
            shown = $"{PartText.QuantityText(two.Value, two.Unit)} · {(one.Pair ? "2×" : "")}{PartText.QuantityText(one.Value, one.Unit)}";
        }
        return sets.Count > 1 ? string.Create(CultureInfo.InvariantCulture, $"{sets.Count} × {shown}").TrimEnd() : shown;
    }

    private static string Times(int count, int reps) =>
        count > 1 ? string.Create(CultureInfo.InvariantCulture, $"{count} × {reps}") : reps.ToString(CultureInfo.InvariantCulture);
}
