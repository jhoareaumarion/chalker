using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Resources;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The display form of a part (ADR 0006): its type tag, its facts and its score, as the list shows it. The score is built from the stored fields, never stored itself.
/// </summary>
internal sealed class PartText(
    IStringLocalizer<Resources.Sessions> text, Chalker.Web.Operations.ChalkerSettings settings,
    SkillCatalogue skills, IStringLocalizer<Resources.Skills> skillText)
{
    /// <summary>
    /// "Renfo Tirage", the name of a Renfo planned for these skills (#306), its skillsets in tree order; "Renfo Back
    /// squat, Deadlift" for one planned for these lifts (ADR 0046), by their names in the order chosen; null when there
    /// is neither.
    /// </summary>
    public string? RenfoName(IReadOnlyList<string> plannedSkills, IReadOnlyList<string> plannedLifts)
    {
        if (plannedLifts.Count > 0)
        {
            return text["Name.Renfo", string.Join(", ", plannedLifts)].Value;
        }

        var skillsets = skills.Skillsets.Where(f => f.Skills.Any(s => plannedSkills.Contains(s.Key))).Select(f => skillText[$"Skillset.{f.Key}"].Value).ToList();
        return skillsets.Count == 0 ? null : text["Name.Renfo", string.Join(" + ", skillsets)].Value;
    }

    /// <summary>
    /// What a session is named by, to be joined with " + ": each part as <paramref name="title"/> says it, and the
    /// name of a planned Renfo in place of all its Renfo parts. The Force parts of the lifts of a Renfo for their PR keep
    /// their own title: once saved, they are Force parts like any other (ADR 0046).
    /// </summary>
    public IReadOnlyList<string> Names(IReadOnlyList<string> plannedSkills, IReadOnlyList<string> plannedLifts, IEnumerable<SessionPart> parts, Func<SessionPart, string> title)
    {
        var all = parts.ToList();
        return all.Any(p => p is AccessoryPart) && RenfoName(plannedSkills, plannedLifts) is { } name
            ? [name, .. all.Where(p => p is not AccessoryPart).Select(title)]
            : [.. all.Select(title)];
    }

    /// <summary>m:ss, as an athlete says a time: "8:42", "12:00", "120:00".</summary>
    public static string Duration(int seconds) => string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");

    /// <summary>A duration in minutes with a prime, seconds only when not zero: "12′", "12′30″" (#102).</summary>
    public static string Minutes(int seconds) => seconds % 60 == 0
        ? string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}′")
        : string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}′{seconds % 60:00}″");

    /// <summary>
    /// The generated title of a part on the sessions list (#102): "2× AMRAP 12′", "EMOM 10′", "For Time · cap 15′",
    /// "For Time", "2× Force 10′", "Libre".
    /// </summary>
    public string Title(SessionPart part) => Marked(part, Times(part) + part switch
    {
        AmrapPart amrap => $"{text["Type.Amrap"]} {Minutes(amrap.DurationSeconds)}",
        ForTimePart { TimeCapSeconds: { } cap } => text["Tag.ForTimeCap", Minutes(cap)],
        EmomPart emom => $"{text["Type.Emom"]} {Minutes(emom.TotalSeconds)}",
        StrengthPart { CapSeconds: { } forceCap } => $"{text["Type.Strength"]} {Minutes(forceCap)}",
        _ => TypeName(part),
    });

    /// <summary>The heaviest load of each lift of a Force part, "Back squat 90 kg" (#103), one entry per lift.</summary>
    public IEnumerable<string> HeaviestLifts(StrengthPart strength) =>
        strength.Heaviest().Select(h => text["Score.Strength", LiftName(strength, h.LiftId), Kilograms(h.LoadKg)].Value);

    /// <summary>
    /// What a part is made of, one entry per line (#102): a Force part's lifts with their sets, else the lines of
    /// its workout text, then its movement lines.
    /// </summary>
    public IReadOnlyList<string> Contents(SessionPart part) => part switch
    {
        StrengthPart strength => [.. strength.LiftIds().Select(id => $"{LiftName(strength, id)} {string.Join(", ", Sets(strength, id))}")],
        _ => [
            .. (part.Description ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            .. part.Lines().Where(sets => sets[0].Movement is not null).Select(sets => Line(part, sets)),
        ],
    };

    /// <summary>The type, with "2× " before it when the part was done more than once (#101).</summary>
    public string Type(SessionPart part) => Marked(part, Times(part) + TypeName(part));

    /// <summary>"AMRAP 12′ · échauffement" for a warm-up part (ADR 0020).</summary>
    private string Marked(SessionPart part, string title) => settings.WarmupEnabled && part.CanBeWarmup && part.IsWarmup ? text["Tag.Warmup", title] : title;

    /// <summary>A warm-up set of a Renfo part, when the warm-up feature is on; a WOD has none (ADR 0028).</summary>
    private bool Warm(SessionPart part, PartMovement set) => settings.WarmupEnabled && part.CanBeWarmup && set.IsWarmup;

    /// <summary>"3× " when the part was done 3 times, else nothing (#101).</summary>
    public static string Times(SessionPart part) => part.Times > 1 ? string.Create(CultureInfo.InvariantCulture, $"{part.Times}× ") : "";

    private string TypeName(SessionPart part) => part switch
    {
        AmrapPart => text["Type.Amrap"],
        ForTimePart => text["Type.ForTime"],
        EmomPart => text["Type.Emom"],
        StrengthPart => text["Type.Strength"],
        AccessoryPart => text["Type.Accessory"],
        _ => text["Type.FreeForm"],
    };

    /// <summary>How an EMOM is cut, which its title does not say: "10 × 60 s".</summary>
    public static (int Count, int Seconds)? Intervals(SessionPart part) =>
        part is EmomPart emom ? (emom.IntervalCount, emom.IntervalSeconds) : null;

    /// <summary>
    /// The score, or null for a part without one: "5t + 12", "87 reps", "1 rep", "8:42", "Cap + 143 reps", "113 reps"
    /// for an EMOM.
    /// A Strength part's summary is its lift and grouped sets: "Back squat : 3 × 5 @ 100 kg, 1 × 3 @ 110 kg".
    /// </summary>
    public string? Score(SessionPart part) => part switch
    {
        AccessoryPart => null,
        // #103: the heaviest load of each lift, "Back squat 90 kg · Front squat 70 kg".
        StrengthPart strength => string.Join(" · ", HeaviestLifts(strength)),
        ForTimePart { TimeSeconds: { } time } => Duration(time),
        ForTimePart forTime => forTime.RepsAtCap == 1 ? text["Score.Capped.One", 1] : text["Score.Capped.Other", forTime.RepsAtCap ?? 0],
        // #520: one number of reps; none for an EMOM saved before it whose sets add up to 0.
        EmomPart { TotalReps: { } total } => Reps(total),
        EmomPart => null,
        AmrapPart { Rounds: 0 } amrap => Reps(amrap.ExtraReps),
        // "5t + 12" (t for tours), "5t" without extra reps.
        AmrapPart amrap => amrap.ExtraReps == 0 ? text["Score.Amrap.Rounds", amrap.Rounds] : text["Score.Amrap.Extra", amrap.Rounds, amrap.ExtraReps],
        _ => null,
    };

    /// <summary>
    /// A movement line on the list (#91, #92): reps first when given, then the quantities,
    /// "12 Power snatch – 25 kg". Several sets (#138) group consecutive identical ones: "5 · 4 · 3 Wall walk – 25 kg"
    /// when they share their quantities, else "DB bench press : 2 × 10 – 12,5 kg · 8 – 15 kg".
    /// </summary>
    public string Line(SessionPart part, IReadOnlyList<PartMovement> sets)
    {
        string Mark(bool warmup) => warmup ? $" {text["Set.Warmup"].Value}" : "";
        var first = sets[0];
        var name = first.Movement!.Name;
        if (Rests(sets) is { } rests)
        {
            return $"{name} – {rests}";
        }

        if (sets.Count == 1)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{first.Reps}{(first.Reps is null ? "" : " ")}{name}{Quantities(first)}{Mark(Warm(part, first))}");
        }

        var groups = new List<(int Count, short? Reps, string Quantities, bool Warmup)>();
        foreach (var set in sets)
        {
            var quantities = Quantities(set);
            if (groups.Count > 0 && groups[^1].Reps == set.Reps && groups[^1].Quantities == quantities && groups[^1].Warmup == Warm(part, set))
            {
                groups[^1] = (groups[^1].Count + 1, set.Reps, quantities, Warm(part, set));
            }
            else
            {
                groups.Add((1, set.Reps, quantities, Warm(part, set)));
            }
        }

        var shared = groups.All(g => g.Quantities == groups[0].Quantities && g.Warmup == groups[0].Warmup);
        var listed = string.Join(" · ", groups.Select(g => SetGroup(g.Count, g.Reps, shared ? "" : g.Quantities) + (shared ? "" : Mark(g.Warmup))));
        if (!shared)
        {
            return $"{name} : {listed}";
        }

        // Without reps, the sets have nothing to say but their number: "3 × Run – 400 m".
        return groups is [{ Reps: null } only]
            ? string.Create(CultureInfo.InvariantCulture, $"{only.Count} × {name}{only.Quantities}{Mark(only.Warmup)}")
            : $"{listed} {name}{groups[0].Quantities}{Mark(groups[0].Warmup)}";
    }

    /// <summary>
    /// The durations of the sets of a rest line (#561), consecutive equal ones grouped: "1:00 · 1:30 · 2:00",
    /// "3 × 1:00"; a set without one is "—". Null when no set has a duration: the line is shown as any other.
    /// </summary>
    public static string? Rests(IReadOnlyList<PartMovement> sets)
    {
        if (sets.All(s => s.RestSeconds is null))
        {
            return null;
        }

        var groups = new List<(int Count, short? Seconds)>();
        foreach (var set in sets)
        {
            if (groups.Count > 0 && groups[^1].Seconds == set.RestSeconds)
            {
                groups[^1] = (groups[^1].Count + 1, set.RestSeconds);
            }
            else
            {
                groups.Add((1, set.RestSeconds));
            }
        }

        return string.Join(" · ", groups.Select(g =>
            (g.Count > 1 ? string.Create(CultureInfo.InvariantCulture, $"{g.Count} × ") : "") + (g.Seconds is { } seconds ? Duration(seconds) : "—")));
    }

    /// <summary>
    /// The sets of a movement line that compare to a 1RM (ADR 0021): those with their reps and a load that is not a
    /// pair of bells. Consecutive sets with the same reps and load make one group, "2 × 10 – 60 kg".
    /// </summary>
    public static IReadOnlyList<(string Text, int Reps, decimal LoadKg)> Loaded(IReadOnlyList<PartMovement> sets)
    {
        var groups = new List<(int Count, short Reps, decimal LoadKg)>();
        foreach (var set in sets)
        {
            if (set.Reps is not { } reps || set.Quantities.FirstOrDefault(q => q.Unit == QuantityUnit.Kg && !q.Pair) is not { Value: var load })
            {
                continue;
            }

            if (groups.Count > 0 && groups[^1].Reps == reps && groups[^1].LoadKg == load)
            {
                groups[^1] = (groups[^1].Count + 1, reps, load);
            }
            else
            {
                groups.Add((1, reps, load));
            }
        }

        return [.. groups.Select(g => (SetGroup(g.Count, g.Reps, $" – {QuantityText(g.LoadKg, QuantityUnit.Kg)}"), (int)g.Reps, g.LoadKg))];
    }

    /// <summary>"3 × 5 – 25 kg": the count when over 1, the reps ("—" when not given), then the quantities.</summary>
    private static string SetGroup(int count, short? reps, string quantities)
    {
        var times = count > 1 ? string.Create(CultureInfo.InvariantCulture, $"{count} × ") : "";
        // "2 × 400 m" rather than "2 × — – 400 m" for a movement counted without reps.
        return reps is { } r ? string.Create(CultureInfo.InvariantCulture, $"{times}{r}{quantities}")
            : quantities.Length > 0 ? times + quantities[" – ".Length..]
            : times + "—";
    }

    private static string Quantities(PartMovement set) =>
        string.Concat(set.OrderedQuantities().Select(q => $" – {(q.Pair ? "2×" : "")}{QuantityText(q.Value, q.Unit)}"));

    /// <summary>A quantity as shown (#92): French number with a space between thousands, then the unit, "1 000 cal/h".</summary>
    public static string QuantityText(decimal value, QuantityUnit unit) =>
        string.Create(CultureInfo.InvariantCulture, $"{value.ToString("#,0.##", French)} {Quantity.Code(unit)}");

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>A Strength part's sets, identical consecutive ones grouped, numbers only (#43): "3 × 5 @ 100 kg".</summary>
    public IEnumerable<string> Sets(StrengthPart strength, Guid liftId) =>
        Groups(strength, liftId).Select(g => text["Set.Group", g.Count, g.Reps, Kilograms(g.LoadKg)].Value + (g.Warmup ? $" {text["Set.Warmup"].Value}" : ""));

    /// <summary>The set groups behind <see cref="Sets"/>: warm-up sets group apart only when the feature is on (ADR 0022).</summary>
    public IReadOnlyList<(int Count, int Reps, decimal LoadKg, bool Warmup, bool Failed)> Groups(StrengthPart strength, Guid liftId) =>
        strength.GroupedSets(liftId, settings.WarmupEnabled);

    /// <summary>The name of a lift of the part, from its sets as loaded.</summary>
    public static string LiftName(StrengthPart strength, Guid liftId) => strength.SetsOf(liftId)[0].Lift?.Name ?? "";

    /// <summary>A load with a decimal comma and its unit: "62,5 kg".</summary>
    public string Kilograms(decimal load) => text["Load", load.ToString("0.##", CultureInfo.CurrentCulture)];


    private string Reps(int count) => count == 1 ? text["Score.Reps.One", count] : text["Score.Reps.Other", count];
}
