using System.Globalization;
using System.Text.RegularExpressions;
using Chalker.Domain;
using Microsoft.AspNetCore.Html;
using Chalker.Web.Resources;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The display form of a part (ADR 0006): its type tag, its facts and its score, as the list shows it. The score is built from the stored fields, never stored itself.
/// </summary>
internal sealed class PartText(
    IStringLocalizer<Resources.Sessions> text, Chalker.Web.Operations.ChalkerSettings settings,
    SkillCatalogue skills, IStringLocalizer<Resources.Skills> skillText, BenchmarkCatalogue benchmarks, MovementCatalogue movements)
{
    /// <summary>
    /// "arm" or "leg" when the reps of this movement in this part are those of each side (#995): in a Renfo only, as in
    /// a WOD the number is usually the total of both.
    /// </summary>
    public string? PerSide(SessionPart part, string movement) => part is AccessoryPart ? movements.Find(Movement.KeyOf(movement))?.PerSide : null;

    /// <summary>"par bras" or "par jambe" for such a movement with reps; null otherwise.</summary>
    public string? Side(SessionPart part, IReadOnlyList<PartMovement> sets) =>
        sets.Any(s => s.Reps is not null) && PerSide(part, sets[0].Movement!.Name) is { } side ? text["Side." + side].Value : null;

    /// <summary>
    /// The benchmark and version a part is an attempt of; null for any other part, and for one whose key the catalogue no
    /// longer knows or whose type no longer fits, which is then shown as an ordinary part (ADR 0047).
    /// </summary>
    public (Benchmark Benchmark, BenchmarkVersion Version)? BenchmarkOf(SessionPart part) =>
        benchmarks.Find(part.BenchmarkKey) is { } benchmark && part.BenchmarkVersion is { } level && benchmark.Fits(part)
            ? (benchmark, benchmark.Version(level))
            : null;

    /// <summary>"Fran · Rx": the name of the benchmark and the label of the version.</summary>
    public string BenchmarkName(Benchmark benchmark, BenchmarkVersion version) =>
        text["Benchmark.Name", benchmark.Name, text["Benchmark.Level." + BenchmarkCatalogue.Code(version.Level)].Value].Value;

    /// <summary>What a modified part changes, in words, one sentence per difference: "La charge du Thruster."</summary>
    public string Words(PrescriptionDifference difference) => difference.Change switch
    {
        PrescriptionChange.Duration => text["Diff.Duration"].Value,
        PrescriptionChange.TimeCap => text["Diff.TimeCap"].Value,
        PrescriptionChange.IntervalSeconds => text["Diff.IntervalSeconds"].Value,
        PrescriptionChange.IntervalCount => text["Diff.IntervalCount"].Value,
        PrescriptionChange.Times => text["Diff.Times"].Value,
        PrescriptionChange.Movement => text["Diff.Movement", difference.Movement ?? ""].Value,
        PrescriptionChange.Sets => text["Diff.Sets", difference.Movement ?? ""].Value,
        PrescriptionChange.Reps => text["Diff.Reps", difference.Movement ?? ""].Value,
        PrescriptionChange.Quantity => text[difference.Unit == QuantityUnit.Kg ? "Diff.Load" : "Diff.Quantity", difference.Movement ?? ""].Value,
        PrescriptionChange.LineAdded => text["Diff.Added", difference.Movement ?? ""].Value,
        _ => text["Diff.Removed", difference.Movement ?? ""].Value,
    };

    /// <summary>The line of a part with what it changes marked (#616): see <see cref="MarkedLine"/>.</summary>
    public IHtmlContent MarkedLine(string line, IReadOnlyList<PartMovement> sets, IEnumerable<PrescriptionDifference> differences, BenchmarkLine? prescribed)
    {
        var whole = false;
        var marks = new List<string>();
        var was = new List<string>();
        foreach (var difference in differences)
        {
            switch (difference.Change)
            {
                case PrescriptionChange.LineAdded:
                    whole = true;
                    break;
                case PrescriptionChange.Sets or PrescriptionChange.Reps:
                    whole = true;
                    was.Add(prescribed is { } scheme && scheme.Reps.All(r => r is not null)
                        ? text["Was.Value", string.Join('-', scheme.Reps)].Value
                        : text["Was.Sets", prescribed?.Sets ?? 0].Value);
                    break;
                case PrescriptionChange.Movement:
                    marks.Add(sets[0].Movement?.Name ?? "");
                    was.Add(text["Was.One", difference.Movement ?? ""].Value);
                    break;
                case PrescriptionChange.Quantity:
                    if (sets[0].Quantities.FirstOrDefault(q => q.Unit == difference.Unit) is { } own)
                    {
                        marks.Add(QuantityText(own.Value, own.Unit));
                    }
                    else
                    {
                        whole = true;
                    }

                    was.Add(text["Was.Value", QuantityText(difference.Prescribed ?? 0, difference.Unit ?? QuantityUnit.Kg)].Value);
                    break;
            }
        }

        var html = new HtmlContentBuilder();
        marks = [.. marks.Where(m => m.Length > 0).Distinct().OrderByDescending(m => m.Length)];
        if (whole || (marks.Count > 0 && marks.Any(m => !line.Contains(m, StringComparison.Ordinal))))
        {
            html.AppendHtml("<span class=\"changed\">").Append(line).AppendHtml("</span>");
        }
        else if (marks.Count == 0)
        {
            html.Append(line);
        }
        else
        {
            var pieces = Regex.Split(line, "(" + string.Join('|', marks.Select(Regex.Escape)) + ")");
            for (var i = 0; i < pieces.Length; i++)
            {
                if (i % 2 == 1)
                {
                    html.AppendHtml("<span class=\"changed\">").Append(pieces[i]).AppendHtml("</span>");
                }
                else
                {
                    html.Append(pieces[i]);
                }
            }
        }

        foreach (var one in was.Distinct())
        {
            html.AppendHtml(" <span class=\"was\">").Append(one).AppendHtml("</span>");
        }

        return html;
    }

    /// <summary>The text, marked as changed when it is (#616).</summary>
    public static IHtmlContent Changed(string value, bool changed) =>
        changed ? new HtmlContentBuilder().AppendHtml("<span class=\"changed\">").Append(value).AppendHtml("</span>") : new HtmlString(System.Net.WebUtility.HtmlEncode(value));

    /// <summary>
    /// A done session as text to paste in a message (#1000): what <see cref="SessionText"/> keeps, written as its page
    /// writes it, under <paramref name="title"/>.
    /// </summary>
    public string Shared(string title, Session session, Func<SessionPart, IReadOnlyList<PrescriptionDifference>?> differences) =>
        SessionText.Write(title, session, differences, new SessionTextWords(
            Head: Head,
            Score: Score,
            ScoreLine: score => text["Share.Score", score],
            Intervals: part => Intervals(part) is { } cut ? text["Fact.Intervals.Value", cut.Count, cut.Seconds].Value : null,
            Headings: Headings,
            Rounds: rounds => Block(0, rounds),
            Heading: heading => text["Share.Heading", heading],
            // A pair of bells is spaced, as the tiles write it: "2 × 22,5 kg".
            Line: (part, sets) => Line(part, sets).Replace("2×", "2 × ", StringComparison.Ordinal),
            LiftName: LiftName,
            Sets: (strength, lift) => Groups(strength, lift).Select(g => text["Set.Group", g.Count, g.Reps, Kilograms(g.LoadKg)].Value
                + (g.Warmup ? $" {text["Set.Warmup"].Value}" : "") + (g.Failed ? $" · {text["Set.Failed"].Value}" : "")),
            InPlaceOf: movement => text["Share.InPlaceOf", movement],
            Modified: text["Modified.Tag"]));

    /// <summary>
    /// The title of a part with its type, or the name of its benchmark, in capitals: "FORCE 15′", "FRAN · Rx". A Renfo
    /// done several times leaves them to the line of its rounds.
    /// </summary>
    private string Head(SessionPart part)
    {
        var french = CultureInfo.CurrentCulture;
        if (BenchmarkOf(part) is { } attempt)
        {
            return Times(part) + BenchmarkName(attempt.Benchmark, attempt.Version).Replace(attempt.Benchmark.Name, attempt.Benchmark.Name.ToUpper(french), StringComparison.Ordinal);
        }

        var type = TypeName(part);
        var title = part is AccessoryPart { BlockRounds: null, Times: > 1 } ? Title(part)[Times(part).Length..] : Title(part);
        return title.Replace(type, type.ToUpper(french), StringComparison.Ordinal);
    }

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
    /// What a session is named by, to be joined with " + ": each part but the rests (#747) as <paramref name="title"/> says it, and the
    /// name of a planned Renfo in place of all its Renfo parts. The Force parts of the lifts of a Renfo for their PR keep
    /// their own title: once saved, they are Force parts like any other (ADR 0046).
    /// </summary>
    public IReadOnlyList<string> Names(IReadOnlyList<string> plannedSkills, IReadOnlyList<string> plannedLifts, IEnumerable<SessionPart> parts, Func<SessionPart, string> title)
    {
        var all = parts.Where(p => p is not RestPart).ToList();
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
    /// "For Time", "2× Force 10′", "Repos 2:00", "Libre".
    /// </summary>
    public string Title(SessionPart part) => BenchmarkOf(part) is { } attempt ? Times(part) + BenchmarkName(attempt.Benchmark, attempt.Version) : Marked(part, Times(part) + part switch
    {
        AmrapPart amrap => $"{text["Type.Amrap"]} {Minutes(amrap.DurationSeconds)}",
        ForTimePart { TimeCapSeconds: { } cap } => text["Tag.ForTimeCap", Minutes(cap)],
        EmomPart emom => $"{text["Type.Emom"]} {Minutes(emom.TotalSeconds)}",
        RestPart rest => $"{text["Type.Rest"]} {Duration(rest.RestSeconds)}",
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
            .. part.Blocks().SelectMany((block, at) => (IEnumerable<string>)[
                .. part.BlockRounds is null ? [] : new[] { Block(at, block.Rounds) },
                .. block.Lines.Where(sets => sets[0].Movement is not null).Select(sets => sets[0].IsBuyIn ? BuyIn(Line(part, sets)) : Line(part, sets))]),
        ],
    };

    /// <summary>What heads the lines of a block (#744): "3 rounds", then "Puis 2 rounds".</summary>
    public string Block(int at, int rounds)
    {
        string said = text[rounds == 1 ? "Block.Rounds.One" : "Block.Rounds.Other", rounds];
        return at == 0 ? said : text["Block.Then", said];
    }

    /// <summary>What heads each group of lines of a part, by the index of its first line: its buy-in and its rounds (#750), or its blocks (#744).</summary>
    public IReadOnlyDictionary<int, string> Headings(SessionPart part)
    {
        if (part.BlockRounds is not null)
        {
            var blocks = part.Blocks();
            return blocks.Select((block, at) => (Line: blocks.Take(at).Sum(b => b.Lines.Count), Title: Block(at, block.Rounds))).ToDictionary(h => h.Line, h => h.Title);
        }

        var buyIn = part.Lines().Count(sets => sets[0].IsBuyIn);
        return buyIn == 0 ? new Dictionary<int, string>() : new Dictionary<int, string> { [0] = text["BuyIn"], [buyIn] = AfterBuyIn(part) };
    }

    /// <summary>"Buy-in 15 cal": what an AMRAP asks once before its rounds (#750).</summary>
    public string BuyIn(string asked) => text["BuyIn.Of", asked];

    /// <summary>"Max reps", in the place of the reps of a movement that has none to give (#750).</summary>
    public string MaxReps => text["MaxReps"];

    /// <summary>What heads the lines that follow a buy-in: "Un tour", or "Ensuite" for a movement in max reps.</summary>
    public string AfterBuyIn(SessionPart part) => part is AmrapPart { IsMaxReps: true } ? text["BuyIn.Then"] : text["Run.Wod.Lines.AmrapPart"];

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
        RestPart => text["Type.Rest"],
        _ => text["Type.FreeForm"],
    };

    /// <summary>How long a movement of an EMOM lasts (#743), "0:30"; null when every one lasts a minute, or has no duration.</summary>
    public static string? Interval(SessionPart part, PartMovement set) =>
        part is EmomPart { ShowsIntervals: true } && set.IntervalSeconds is { } seconds ? Duration(seconds) : null;

    /// <summary>How an EMOM is cut, which its title does not say: "10 × 60 s"; null when its movements say how long each lasts.</summary>
    public static (int Count, int Seconds)? Intervals(SessionPart part) =>
        part is EmomPart { ShowsIntervals: false } emom ? (emom.IntervalCount, emom.IntervalSeconds) : null;

    /// <summary>
    /// The score, or null for a part without one: "5t + 12", "87 reps", "1 rep", "8:42", "Cap + 15 reps manquantes", "113 reps"
    /// for an EMOM.
    /// A Strength part's summary is its lift and grouped sets: "Back squat : 3 × 5 @ 100 kg, 1 × 3 @ 110 kg".
    /// </summary>
    public string? Score(SessionPart part) => part switch
    {
        AccessoryPart => null,
        // #103: the heaviest load of each lift, "Back squat 90 kg · Front squat 70 kg".
        StrengthPart strength => string.Join(" · ", HeaviestLifts(strength)),
        ForTimePart { TimeSeconds: { } time } => Duration(time),
        // ADR 0049: a part of a plan has no score yet.
        ForTimePart { Outcome: null } => null,
        ForTimePart { RepsMissing: { } missing } => text[missing == 1 ? "Score.Capped.One" : "Score.Capped.Other", missing],
        // Saved before ADR 0053, with a total nobody knows: "Cap, 143 reps faites".
        ForTimePart forTime => text[forTime.RepsAtCap == 1 ? "Score.CappedDone.One" : "Score.CappedDone.Other", forTime.RepsAtCap ?? 0],
        // #520: one number of reps; none for an EMOM saved before it whose sets add up to 0.
        EmomPart { TotalReps: { } total } => Reps(total),
        EmomPart => null,
        AmrapPart { Rounds: null } => null,
        AmrapPart { Rounds: 0 } amrap => Reps(amrap.ExtraReps ?? 0),
        // "5t + 12" (t for tours), "5t" without extra reps.
        AmrapPart amrap => amrap.ExtraReps is null or 0 ? text["Score.Amrap.Rounds", amrap.Rounds!.Value] : text["Score.Amrap.Extra", amrap.Rounds!.Value, amrap.ExtraReps.Value],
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

        // "Burpee – 0:30", in an EMOM whose movements do not all last a minute (#743).
        if (Interval(part, first) is { } lasts)
        {
            name = $"{name} – {lasts}";
        }

        if (!first.IsBuyIn && part is AmrapPart { IsMaxReps: true })
        {
            return $"{name} – {text["MaxReps.Line"].Value}{Quantities(first)}";
        }

        if (Side(part, sets) is { } side)
        {
            name = $"{name} {side}";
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

    private static string Quantities(PartMovement set)
    {
        var all = set.OrderedQuantities().ToList();
        // A time with its load (#746): « Plank – 45 s · 10 kg », the time first.
        if (all.Count == 2 && all.Any(q => q.Unit == QuantityUnit.Kg) && all.Any(q => q.Unit is QuantityUnit.Second or QuantityUnit.Minute))
        {
            return " – " + string.Join(" · ", all.OrderBy(q => q.Unit == QuantityUnit.Kg).Select(q => $"{(q.Pair ? "2×" : "")}{QuantityText(q.Value, q.Unit)}"));
        }

        return string.Concat(all.Select(q => $" – {(q.Pair ? "2×" : "")}{QuantityText(q.Value, q.Unit)}"));
    }

    /// <summary>A quantity as shown (#92): French number with a space between thousands, then the unit, "1 000 cal/h".</summary>
    public static string QuantityText(decimal value, QuantityUnit unit) =>
        string.Create(CultureInfo.InvariantCulture, $"{value.ToString("#,0.##", French)} {Quantity.Code(unit)}");

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>A Strength part's sets, identical consecutive ones grouped, numbers only (#43): "3 × 5 @ 100 kg".</summary>
    public IEnumerable<string> Sets(StrengthPart strength, Guid liftId) =>
        Groups(strength, liftId).Select(g => text["Set.Group", g.Count, g.Reps, Kilograms(g.LoadKg)].Value + (g.Percent is { } percent ? $" · {text["Set.Percent", percent].Value}" : "") + (g.Warmup ? $" {text["Set.Warmup"].Value}" : ""));

    /// <summary>The set groups behind <see cref="Sets"/>: warm-up sets group apart only when the feature is on (ADR 0022).</summary>
    public IReadOnlyList<(int Count, int Reps, decimal LoadKg, bool Warmup, bool Failed, int? Percent)> Groups(StrengthPart strength, Guid liftId) =>
        strength.GroupedSets(liftId, settings.WarmupEnabled);

    /// <summary>The name of a lift of the part, from its sets as loaded.</summary>
    public static string LiftName(StrengthPart strength, Guid liftId) => strength.SetsOf(liftId)[0].Lift?.Name ?? "";

    /// <summary>A load with a decimal comma and its unit: "62,5 kg".</summary>
    public string Kilograms(decimal load) => text["Load", load.ToString("0.##", CultureInfo.CurrentCulture)];


    private string Reps(int count) => count == 1 ? text["Score.Reps.One", count] : text["Score.Reps.Other", count];
}
