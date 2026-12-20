using Chalker.Domain;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Chalker.Web.Pages.Sessions;

/// <summary>One part of the session form, bound as <c>Parts[i].*</c>, with every value as typed.</summary>
public sealed class PartForm
{
    /// <summary>The part types in the order of the type buttons (#78), the scored ones first, with their form value.</summary>
    public static readonly IReadOnlyList<(PartType Type, string Value)> Types =
    [
        (PartType.Amrap, "amrap"),
        (PartType.ForTime, "for_time"),
        (PartType.Emom, "emom"),
        (PartType.Strength, "strength"),
        (PartType.Accessory, "accessory"),
        (PartType.FreeForm, "free_form"),
        (PartType.Rest, "rest"),
    ];

    /// <summary>
    /// The types the form offers a part of type <paramref name="chosen"/>: a rest (#747) is entered step by step, and the form
    /// shows and keeps one without offering it to another part (ADR 0053).
    /// </summary>
    public static IEnumerable<(PartType Type, string Value)> Offered(PartType? chosen) =>
        Types.Where(t => t.Type != PartType.Rest || chosen == PartType.Rest);

    /// <summary>The name a type goes by in the classes that show its fields (<c>t-amrap</c>, <c>if-amrap</c>, #78).</summary>
    public static string ClassOf(PartType type) => type switch
    {
        PartType.Amrap => "amrap",
        PartType.ForTime => "fortime",
        PartType.Emom => "emom",
        PartType.Strength => "strength",
        PartType.Accessory => "accessory",
        PartType.Rest => "rest",
        _ => "free",
    };

    /// <summary>The type chosen, as its form value; a new part has none (#78).</summary>
    public string? Type { get; set; }

    public string? Description { get; set; }

    /// <summary>How many times the part was done (#101), as typed; 1 for a new part.</summary>
    public string? Times { get; set; } = "1";

    /// <summary>
    /// The rounds of a For Time of one block (#791), in place of <see cref="Times"/>; null from a page or a queued entry
    /// from before, whose count becomes the rounds on saving. A part already in rounds has <see cref="BlockRounds"/>.
    /// </summary>
    public string? SoleRounds { get; set; }

    /// <summary>The part is the search for a first max of a strength lift (#571): set by the PR session page, kept by later edits.</summary>
    public bool FirstPrSearch { get; set; }

    /// <summary>The part is a warm-up (ADR 0020).</summary>
    public bool Warmup { get; set; }

    /// <summary>
    /// The text of the whiteboard block the part was read from (#462, ADR 0041), carried by the form until it is saved
    /// and kept by later edits; null for a part entered by hand.
    /// </summary>
    public string? SourceText { get; set; }

    /// <summary>The type the part was read as: a part whose type the athlete changed is no longer the one read (#462).</summary>
    public string? SourceType { get; set; }

    /// <summary>
    /// The benchmark and version the part is an attempt of (#601, ADR 0047), as the two hidden fields carry them through
    /// every round trip of the form. They are checked when saved: a type changed since drops them.
    /// </summary>
    public string? BenchmarkKey { get; set; }

    public string? BenchmarkVersion { get; set; }

    /// <summary>The benchmark the part is an attempt of, while it is still of the type that benchmark has.</summary>
    public Benchmark? MarkedBenchmark(BenchmarkCatalogue catalogue) =>
        catalogue.Find(BenchmarkKey) is { } benchmark && BenchmarkCatalogue.LevelFromCode(BenchmarkVersion) is not null
            && ChosenType is { } type && type == benchmark.Type ? benchmark : null;

    /// <summary>The count typed, when it is a whole number from 1 to 10.</summary>
    public int? TimesValue => int.TryParse(Times, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var t) && t is >= 1 and <= SessionPart.MaxTimes ? t : null;

    /// <summary>The duration of a rest between two parts (#747), as typed: "2:00", or whole minutes.</summary>
    public string? Rest { get; set; }

    /// <summary>The AMRAP duration in whole minutes (#121), as typed.</summary>
    public string? DurationMin { get; set; }

    public string? Rounds { get; set; } = "0";

    public string? ExtraReps { get; set; } = "0";

    /// <summary>
    /// What was done of each movement line in an AMRAP's last round (#521), as typed in its tile, at the same index as
    /// <see cref="Movements"/>.
    /// </summary>
    public List<string?> LastRound { get; set; } = [];

    /// <summary>The tile of line <paramref name="index"/>, or null.</summary>
    public string? LastRoundAt(int index) => index < LastRound.Count ? LastRound[index] : null;

    /// <summary>
    /// The bar above the tiles (#521): <c>full</c> for "Tour complet", <c>partial</c> for "Tour incomplet", which a new
    /// part starts on; <c>total</c> for extra reps typed as one total (ADR 0053). Null in a post from a page before the
    /// tiles, which keeps the extra reps typed (ADR 0025).
    /// </summary>
    public string? LastRoundState { get; set; }

    /// <summary>"Tour complet" is chosen.</summary>
    public bool FullRound => LastRoundState == "full";

    /// <summary>The extra reps are one total, not told movement by movement.</summary>
    public bool TotalRound => LastRoundState == "total";

    /// <summary>
    /// What line <paramref name="index"/> counts in one round and its unit (#521): the most its tile takes. 0 for a rest
    /// line, a line that counts nothing, or a movement no longer in the catalogue: such a line has no tile.
    /// </summary>
    public (int Count, QuantityUnit? Unit) TileOf(int index, MovementChoices choices) =>
        index < Movements.Count && choices.Find(Movements[index]) is { } movement && Line(movement, index) is var line
            ? (RoundCountsOf(choices).Counts[index], SessionInput.LineUnit(line))
            : (0, null);

    /// <summary>
    /// The rounds the lines make from their sets (#684), or null when the rounds are typed: the rule is
    /// <see cref="SessionInput.RoundCounts(IReadOnlyList{IReadOnlyList{int}})"/>.
    /// </summary>
    public int? SetRounds(MovementChoices choices) => RoundCountsOf(choices).Rounds;

    /// <summary>The rounds and the counts of the tiles, one per line of <see cref="Movements"/>; 0 for a line not in the catalogue.</summary>
    private (int? Rounds, int[] Counts) RoundCountsOf(MovementChoices choices)
    {
        var found = Movements.Select((id, i) => (Choice: choices.Find(id), Index: i)).Where(l => l.Choice is not null).ToList();
        var (rounds, counts) = SessionInput.RoundCounts([.. found.Select(l => Line(l.Choice!, l.Index))]);
        var all = new int[Movements.Count];
        for (var k = 0; k < found.Count; k++)
        {
            all[found[k].Index] = counts[k];
        }

        return (rounds, all);
    }

    /// <summary>
    /// Spreads <paramref name="extraReps"/> over the tiles of the last round in line order, each up to its line's count
    /// (#521): what a photo read (#428). When they do not fit in one round, the tiles stay empty.
    /// </summary>
    public void SpreadLastRound(int extraReps, MovementChoices choices)
    {
        AlignReps();
        var spread = SessionInput.Spread(extraReps, [.. Movements.Select((_, i) => TileOf(i, choices).Count)]);
        LastRound = [.. Movements.Select((_, i) => spread is null ? null : Text(spread[i]))];
    }

    public string? CapMin { get; set; }

    /// <summary><c>finished</c> or <c>capped</c>; a new For Time part starts as finished.</summary>
    public string? Outcome { get; set; } = "finished";

    public string? TimeMin { get; set; }

    public string? TimeSec { get; set; }

    /// <summary>The reps left to do at the cap (#749).</summary>
    public string? RepsMissing { get; set; }

    /// <summary>
    /// The reps done at the cap: a score saved so before ADR 0053, which the form shows and corrects as such, or one posted
    /// by a page, a draft or the outbox from before it.
    /// </summary>
    public string? RepsAtCap { get; set; }

    /// <summary>The length of an EMOM interval in seconds; 60 by default (#33).</summary>
    public string? IntervalSeconds { get; set; } = "60";

    public string? IntervalCount { get; set; }

    /// <summary>
    /// The result of an EMOM (#490, #520), a number of reps, as typed. Blank, the form shows the sum of the sets and
    /// saving takes it.
    /// </summary>
    public string? TotalReps { get; set; }

    /// <summary>
    /// What was read next to my first name on the board for an EMOM (#490): shown under its result to be checked, only
    /// on the form the photo fills; null for any other part.
    /// </summary>
    [BindNever]
    public ReadEntry? ReadFromBoard { get; set; }

    /// <summary>The lift of a one-lift Strength part, as a form before #103 sends it; read as the first lift.</summary>
    public string? Lift { get; set; }

    /// <summary>The lifts of a Force part (#103), as the lists send them, in order.</summary>
    public List<string?> Lifts { get; set; } = [];

    /// <summary>The required cap of a Force part (#103), as typed.</summary>
    public string? ForceCapMin { get; set; }

    /// <summary>The lifts as shown: <see cref="Lifts"/>, else the single <see cref="Lift"/>; always one at least.</summary>
    public List<string?> LiftList()
    {
        if (Lifts.Count == 0)
        {
            Lifts.Add(Lift);
        }

        return Lifts;
    }

    public List<SetForm> Sets { get; set; } = [new()];

    /// <summary>The ids of the movement lines of the part (#60, #91), in order, as the hidden fields send them.</summary>
    public List<string> Movements { get; set; } = [];

    /// <summary>
    /// The 0-based indexes of the lines of an AMRAP's buy-in (#750), which come first. The form keeps the buy-in of a part
    /// that has one; only « WOD libre » makes one (ADR 0053).
    /// </summary>
    public List<int> BuyIn { get; set; } = [];

    /// <summary>
    /// The durations of the lines of an EMOM done in turn (#743), each naming its line. The form keeps and corrects those of a
    /// part that has some; only « WOD libre » gives them (ADR 0053).
    /// </summary>
    public List<LineIntervalForm> Intervals { get; set; } = [];

    /// <summary>The duration of line <paramref name="line"/> as typed; null on a part that has none.</summary>
    /// <summary>The rounds of each block as typed (#744), empty for a part without blocks: the form keeps and corrects those a part has.</summary>
    public List<string?> BlockRounds { get; set; } = [];

    /// <summary>The block of each line, from 0. A line added since has none: it is in the last one.</summary>
    public List<int> BlockOf { get; set; } = [];

    public int BlockAt(int line) => line < BlockOf.Count ? BlockOf[line] : Math.Max(0, BlockRounds.Count - 1);

    public LineIntervalForm? IntervalAt(int line) => Intervals.Find(x => x.Line == line);

    /// <summary>
    /// The movements read from a photo that the catalogue does not know (#427), each to be created or replaced before
    /// the session can be saved. They are not lines yet: a line is added when the athlete resolves one.
    /// </summary>
    public List<UnresolvedLine> Unresolved { get; set; } = [];

    /// <summary>
    /// Adds a line for <paramref name="movement"/> with the reps of each set and, on a movement loaded in kg, a single
    /// load; what is not valid is left out and the line starts with the usual defaults (#427). False when the part
    /// already has the most lines.
    /// </summary>
    public bool AddLine(MovementChoice movement, IReadOnlyList<int>? reps, decimal? load)
    {
        if (Movements.Count >= PartMovement.MaxPerPart)
        {
            return false;
        }

        AlignReps();
        var line = Movements.Count;
        var sets = (reps ?? []).Where(r => r is >= 1 and <= PartMovement.MaxReps).Take(PartMovement.MaxSets).ToList();
        string? value = load is { } l && movement.LoadInKg && Quantity.Parse(Number(l), QuantityUnit.Kg).Problem is null ? Number(l) : null;
        Movements.Add(movement.Id.ToString());
        Reps.Add(movement.IsRest ? null : sets.Count > 0 ? sets[0].ToString(System.Globalization.CultureInfo.InvariantCulture) : null);
        Open.Add(false);
        LastRound.Add(null);
        if (value is not null)
        {
            Qty.Add(new QuantityForm { Line = line, Unit = Quantity.Code(QuantityUnit.Kg), Value = value });
        }

        foreach (var more in sets.Skip(1))
        {
            MoreSets.Add(new LineSetForm { Line = line, Reps = more.ToString(System.Globalization.CultureInfo.InvariantCulture), Unit = value is null ? null : Quantity.Code(QuantityUnit.Kg), Value = value });
        }

        return true;
    }

    /// <summary>The reps of each movement line, as typed, at the same index as <see cref="Movements"/> (#91).</summary>
    public List<string?> Reps { get; set; } = [];

    /// <summary>The quantity of every line (#92, #120), each with the 0-based index of its line; one per line once filled.</summary>
    public List<QuantityForm> Qty { get; set; } = [];

    /// <summary>The quantities of line <paramref name="line"/>, in order.</summary>
    public List<QuantityForm> QuantitiesOf(int line) => [.. Qty.Where(q => q.Line == line)];

    /// <summary>The sets after the first of every line (#138), each with the 0-based index of its line, in order.</summary>
    public List<LineSetForm> MoreSets { get; set; } = [];

    /// <summary>
    /// The sets of line <paramref name="line"/> (#138), at least one: the first from <see cref="Reps"/> and
    /// <see cref="Qty"/>, then <see cref="MoreSets"/>. Each has its own unit and "×2".
    /// </summary>
    public List<(string? Reps, QuantityForm? Quantity, bool Warmup)> LineSetsOf(int line)
    {
        var first = QuantitiesOf(line).FirstOrDefault();
        return [
            (RepsAt(line), first, first?.Warmup == true),
            .. MoreSets.Where(s => s.Line == line).Select(s => (s.Reps, first is null ? null : new QuantityForm { Line = line, Unit = s.Unit, Pair = s.Pair, Value = s.Value, Original = s.Original, ExtraUnit = s.ExtraUnit, ExtraValue = s.ExtraValue, ExtraPair = s.ExtraPair }, s.Warmup)),
        ];
    }

    /// <summary>The reps typed on line <paramref name="index"/>, or null.</summary>
    public string? RepsAt(int index) => index < Reps.Count ? Reps[index] : null;

    /// <summary>The reps a new movement line starts with (#120).</summary>
    public const string DefaultReps = "10";

    /// <summary>The value a new cal quantity starts with (#120).</summary>
    public const string DefaultCalories = "10";

    /// <summary>
    /// Gives every movement line exactly one quantity (#120): a line saved with several keeps its first (#92); a line
    /// without one gets the movement's default unit, or none, with its default value: the athlete's for a standard
    /// quantity, 10 for cal, else empty. A line of an EMOM done in turn has a duration in its place, so it starts empty
    /// (#743). A rest line has no quantity and a line that takes no reps has no reps.
    /// </summary>
    public void OneQuantityPerLine(MovementChoices choices, Func<StandardKind, decimal> defaultFor)
    {
        AlignReps();
        var filled = new List<QuantityForm>();
        for (var line = 0; line < Movements.Count; line++)
        {
            if (choices.Find(Movements[line]) is not { } movement)
            {
                continue;
            }

            if (!movement.TakesReps && !movement.IsRest)
            {
                Reps[line] = null;
                MoreSets.ForEach(s => s.Reps = s.Line == line ? null : s.Reps);
            }

            if (movement.IsRest)
            {
                // #561: a rest set has a duration only, typed in its reps.
                MoreSets.ForEach(s => (s.Unit, s.Value, s.Pair, s.Original, s.Warmup) = s.Line == line ? (null, null, false, null, false) : (s.Unit, s.Value, s.Pair, s.Original, s.Warmup));
                continue;
            }

            if (Qty.FirstOrDefault(q => q.Line == line) is { } first)
            {
                filled.Add(first);
                continue;
            }

            var (code, value) = DefaultQuantity(movement, defaultFor);
            filled.Add(new QuantityForm { Line = line, Unit = code, Value = IntervalAt(line) is null ? value : "" });
            // A set added before its line had a quantity starts in the same unit.
            MoreSets.ForEach(s => s.Unit = s.Line == line ? s.Unit ?? code : s.Unit);
        }

        Qty = filled;
        // A set of a line that is gone goes with it.
        MoreSets = [.. MoreSets.Where(s => s.Line >= 0 && s.Line < Movements.Count && choices.Find(Movements[s.Line]) is not null).OrderBy(s => s.Line)];
    }

    private static (string? Unit, string? Value) DefaultQuantity(MovementChoice movement, Func<StandardKind, decimal> defaultFor)
    {
        var unit = movement.DefaultUnit;
        var value = unit == QuantityUnit.Cal ? DefaultCalories
            : Standards.For(movement.Implements, unit) is { } kind ? Number(defaultFor(kind))
            : null;
        return (unit is { } u ? Quantity.Code(u) : null, value);
    }

    /// <summary>
    /// Puts <paramref name="movement"/> on the line being replaced (#172), and closes its picker. The sets, reps,
    /// quantities and warm-up marks stay as configured. Only what cannot carry over changes: a rest has a duration
    /// instead of reps on each set (#561), a line that had no reps starts with the usual ones, and a line with no value
    /// typed takes the new movement's unit and default.
    /// </summary>
    public void Replace(MovementChoice movement, MovementChoices choices, Func<StandardKind, decimal> defaultFor)
    {
        if (Replacing is not { } line || line < 0 || line >= Movements.Count)
        {
            return;
        }

        AlignReps();
        var old = choices.Find(Movements[line]);
        Movements[line] = movement.Id.ToString();
        Open[line] = true;
        var more = MoreSets.Where(s => s.Line == line).ToList();
        if (movement.IsRest)
        {
            if (old?.IsRest != true)
            {
                Reps[line] = null;
                more.ForEach(s => s.Reps = null);
            }
        }
        else if (old?.TakesReps != true && movement.TakesReps)
        {
            Reps[line] = DefaultReps;
            more.ForEach(s => s.Reps = DefaultReps);
        }

        var quantities = QuantitiesOf(line);
        // #476: a movement with no unit drops the line's units and values.
        if (movement.NoUnit || quantities.All(q => string.IsNullOrWhiteSpace(q.Value)) && more.All(s => string.IsNullOrWhiteSpace(s.Value)))
        {
            var (unit, value) = DefaultQuantity(movement, defaultFor);
            quantities.ForEach(q => (q.Unit, q.Value, q.Pair, q.Original, q.ExtraUnit, q.ExtraValue, q.ExtraPair) = (unit, value, false, null, null, null, false));
            more.ForEach(s => (s.Unit, s.Value, s.Pair, s.Original, s.ExtraUnit, s.ExtraValue, s.ExtraPair) = (unit, value, false, null, null, null, false));
        }
        else
        {
            // #97: a value off the new movement's standard list stays offered, as a value saved off the list does.
            quantities.ForEach(q => q.Original = q.Value);
            more.ForEach(s => s.Original = s.Value);
        }

        (Replacing, Query, NewName) = (null, null, null);
    }

    /// <summary>
    /// Sets line <paramref name="line"/> to <paramref name="movement"/> with these reps and this quantity on every
    /// set, or the movement's default quantity when <paramref name="load"/> is null (#252). The number of sets, the
    /// warm-up marks and the reps typed stay, unless the movement takes none.
    /// </summary>
    public void Reset(int line, MovementChoice movement, string? reps, (string Unit, string Value, bool Pair)? load, Func<StandardKind, decimal> defaultFor)
    {
        AlignReps();
        Movements[line] = movement.Id.ToString();
        Reps[line] = reps is null ? null : Reps[line] ?? reps;
        var (unit, value) = load is { } l && !movement.NoUnit ? (l.Unit, l.Value) : DefaultQuantity(movement, defaultFor);
        var pair = load?.Pair == true && !movement.NoUnit;
        var warmup = QuantitiesOf(line).FirstOrDefault()?.Warmup == true;
        Qty.RemoveAll(q => q.Line == line);
        Qty.Add(new QuantityForm { Line = line, Unit = unit, Value = value, Pair = pair, Warmup = warmup });
        foreach (var set in MoreSets.Where(s => s.Line == line))
        {
            set.Reps = reps is null ? null : set.Reps ?? reps;
            (set.Unit, set.Value, set.Pair, set.Original, set.ExtraUnit, set.ExtraValue, set.ExtraPair) = (unit, value, pair, null, null, null, false);
        }
    }

    /// <summary>The movements a random draw took off this part (#252), not to be drawn again before the others.</summary>
    public List<string> Drawn { get; set; } = [];

    /// <summary>The line just drawn (#261), whose die spins.</summary>
    [BindNever]
    public int? Rolled { get; set; }

    /// <summary>
    /// Makes <see cref="Reps"/>, <see cref="Open"/> and <see cref="LastRound"/> as long as <see cref="Movements"/>, so
    /// that a line action moves them all.
    /// </summary>
    public void AlignReps()
    {
        while (LastRound.Count < Movements.Count)
        {
            LastRound.Add(null);
        }

        if (LastRound.Count > Movements.Count)
        {
            LastRound.RemoveRange(Movements.Count, LastRound.Count - Movements.Count);
        }

        while (Reps.Count < Movements.Count)
        {
            Reps.Add(null);
        }

        if (Reps.Count > Movements.Count)
        {
            Reps.RemoveRange(Movements.Count, Reps.Count - Movements.Count);
        }

        while (Open.Count < Movements.Count)
        {
            Open.Add(false);
        }

        if (Open.Count > Movements.Count)
        {
            Open.RemoveRange(Movements.Count, Open.Count - Movements.Count);
        }
    }

    /// <summary>Whether each movement line is unfolded (#173), at the same index as <see cref="Movements"/>.</summary>
    public List<bool> Open { get; set; } = [];

    /// <summary>Whether line <paramref name="index"/> is unfolded.</summary>
    public bool OpenAt(int index) => index < Open.Count && Open[index];

    /// <summary>
    /// Gives a set whose line chooses its unit and "×2" once (#173) those of the line's first set.
    /// </summary>
    public void ShareUnits()
    {
        foreach (var set in MoreSets.Where(s => s.SharedUnit))
        {
            if (Qty.FirstOrDefault(q => q.Line == set.Line) is { } first)
            {
                (set.Unit, set.Pair) = (first.Unit, first.Pair);
            }
        }
    }

    /// <summary>Whether the movement picker is open.</summary>
    public bool Picking { get; set; }

    /// <summary>The 0-based line whose movement the picker replaces (#172), or null.</summary>
    public int? Replacing { get; set; }

    /// <summary>The picker's search, as typed.</summary>
    public string? Query { get; set; }

    /// <summary>The movements ticked in the picker, not yet added.</summary>
    public List<string> Add { get; set; } = [];

    /// <summary>The name of a missing movement to add to the catalogue (#62), as typed.</summary>
    public string? NewName { get; set; }

    /// <summary>Starts the value of a movement line whose movement is not in the catalogue yet (#199).</summary>
    public const string NewPrefix = "new:";

    /// <summary>Why the last missing movement was not added, if it was not.</summary>
    [BindNever]
    public NewMovementError? NewError { get; set; }

    /// <summary>The movement or lift that already has the name typed, after a refused duplicate.</summary>
    [BindNever]
    public MovementChoice? Existing { get; set; }

    /// <summary>The name of the movement just added to the catalogue and the part.</summary>
    [BindNever]
    public string? Added { get; set; }

    public string? Note { get; set; }

    /// <summary>The type chosen, or null when none is: a new part, or an unknown value (#78).</summary>
    public PartType? ChosenType => Types.FirstOrDefault(t => t.Value == Type) is { Value: not null } known ? known.Type : null;

    /// <summary>
    /// A saved part as the form shows it to be done again (#402): what it is made of, without the result it had.
    /// </summary>
    public static PartForm CopyOf(SessionPart part)
    {
        var form = From(part);
        var blank = new PartForm();
        (form.Rounds, form.ExtraReps, form.Outcome, form.TimeMin, form.TimeSec, form.RepsMissing, form.RepsAtCap, form.TotalReps) =
            (blank.Rounds, blank.ExtraReps, blank.Outcome, blank.TimeMin, blank.TimeSec, blank.RepsMissing, blank.RepsAtCap, blank.TotalReps);
        // #521: nor the last round.
        (form.LastRound, form.LastRoundState) = ([], null);
        // A copy is entered by the athlete, not read from a photo, and is no attempt of a benchmark until marked (#602).
        (form.SourceText, form.SourceType) = (null, null);
        (form.BenchmarkKey, form.BenchmarkVersion) = (null, null);
        return form;
    }

    /// <summary>
    /// A part as a benchmark version prescribes it (#601, ADR 0047): the type's parameters, the version's text in the
    /// description, and one movement line per catalogue line with its sets, reps and quantities, the load being the one of
    /// <paramref name="loads"/>. The part is marked as an attempt of that version; the result is left to enter. A line
    /// whose movement the catalogue of the athlete lacks is left out.
    /// </summary>
    public static PartForm ForBenchmark(Benchmark benchmark, BenchmarkVersion version, Sex loads, MovementChoices choices)
    {
        var form = new PartForm
        {
            Type = Types.First(t => t.Type == benchmark.Type).Value,
            Description = version.Description,
            BenchmarkKey = benchmark.Key,
            BenchmarkVersion = BenchmarkCatalogue.Code(version.Level),
            DurationMin = version.DurationSeconds is { } duration ? WholeMinutes(duration) : null,
            CapMin = version.TimeCapSeconds is { } cap ? WholeMinutes(cap) : null,
        };
        if (benchmark.Type == PartType.Emom)
        {
            (form.IntervalSeconds, form.IntervalCount) = (Text(version.IntervalSeconds!.Value), Text(version.IntervalCount!.Value));
        }

        foreach (var line in version.Lines)
        {
            if (choices.All.FirstOrDefault(m => m.Name == line.Movement) is not { } movement)
            {
                continue;
            }

            form.AlignReps();
            var index = form.Movements.Count;
            (QuantityUnit Unit, decimal Value)? quantity = line.Load is { } load ? (QuantityUnit.Kg, load.For(loads)) : line.Quantities.Count > 0 ? line.Quantities[0] : null;
            string? Reps(int? reps) => reps is { } r ? Text(r) : null;
            form.Movements.Add(movement.Id.ToString());
            form.Reps.Add(Reps(line.Reps[0]));
            form.Open.Add(false);
            form.LastRound.Add(null);
            if (quantity is { } q)
            {
                form.Qty.Add(new QuantityForm { Line = index, Unit = Quantity.Code(q.Unit), Value = Number(q.Value), Original = Number(q.Value) });
            }

            foreach (var more in line.Reps.Skip(1))
            {
                form.MoreSets.Add(new LineSetForm { Line = index, Reps = Reps(more), Unit = quantity is { } m ? Quantity.Code(m.Unit) : null, Value = quantity is { } n ? Number(n.Value) : null, Original = quantity is { } o ? Number(o.Value) : null });
            }
        }

        return form;
    }

    // The quantities of a saved set as the form shows them: all of them, trimmed to one later, but a Renfo set keeps its
    // first and carries the next beside it (#746), the load before the time, as they are ordered.
    private static IEnumerable<QuantityForm> QuantitiesOf(SessionPart part, int line, PartMovement set)
    {
        var all = set.OrderedQuantities().ToList();
        foreach (var (q, k) in all.Select((q, k) => (q, k)).Where(x => part is not AccessoryPart || x.k == 0))
        {
            var form = new QuantityForm { Line = line, Unit = Quantity.Code(q.Unit), Value = Number(q.Value), Pair = q.Pair, Original = Number(q.Value), Warmup = set.IsWarmup };
            if (part is AccessoryPart && all.Count > 1)
            {
                (form.ExtraUnit, form.ExtraValue, form.ExtraPair) = (Quantity.Code(all[1].Unit), Number(all[1].Value), all[1].Pair);
            }

            yield return form;
        }
    }

    /// <summary>A saved part as the form shows it for editing (#34): every value as an athlete would type it.</summary>
    public static PartForm From(SessionPart part)
    {
        var lines = part.Lines();
        // A set saved without a quantity shows the unit and the "×2" of the first set of its line that has one.
        var units = lines.Select(sets => sets.SelectMany(s => s.OrderedQuantities()).FirstOrDefault()).ToList();
        var form = new PartForm
        {
            Description = part.Description,
            Times = Text(part.Times),
            Warmup = part.IsWarmup,
            FirstPrSearch = part is StrengthPart { FirstPrSearch: true },
            BenchmarkKey = part.BenchmarkKey,
            BenchmarkVersion = part.BenchmarkVersion is { } level ? BenchmarkCatalogue.Code(level) : null,
            Movements = [.. lines.Select(sets => sets[0].MovementId.ToString())],
            BuyIn = [.. Enumerable.Range(0, lines.Count).Where(i => lines[i][0].IsBuyIn)],
            Intervals = [.. lines.SelectMany((sets, line) => sets[0].IntervalSeconds is { } seconds ? [new LineIntervalForm { Line = line, Value = PartText.Duration(seconds) }] : Array.Empty<LineIntervalForm>())],
            BlockRounds = [.. (part.BlockRounds ?? []).Select(rounds => Text(rounds))],
            BlockOf = part.BlockRounds is null ? [] : [.. lines.Select(sets => (int)sets[0].Block)],
            Reps = [.. lines.Select(sets => RepsText(sets[0]))],
            Qty = [.. lines.SelectMany((sets, line) => units[line] is not { } unit
                // The warm-up mark is on the quantity of the first set, even when it has none.
                ? sets[0].IsWarmup ? [new QuantityForm { Line = line, Warmup = true }] : []
                : sets[0].OrderedQuantities().Any()
                    ? QuantitiesOf(part, line, sets[0])
                    : [new QuantityForm { Line = line, Unit = Quantity.Code(unit.Unit), Pair = unit.Pair, Warmup = sets[0].IsWarmup }])],
            MoreSets = [.. lines.SelectMany((sets, line) => sets.Skip(1).Select(set =>
            {
                var own = set.OrderedQuantities().FirstOrDefault();
                var value = own is null ? null : Number(own.Value);
                var shown = own ?? units[line];
                var extra = part is AccessoryPart && own is not null ? set.OrderedQuantities().Skip(1).FirstOrDefault() : null;
                return new LineSetForm { Line = line, Reps = RepsText(set), Unit = shown is null ? null : Quantity.Code(shown.Unit), Pair = shown?.Pair == true, Value = value, Original = value, Warmup = set.IsWarmup, ExtraUnit = extra is null ? null : Quantity.Code(extra.Unit), ExtraValue = extra is null ? null : Number(extra.Value), ExtraPair = extra?.Pair == true };
            }))],
        };
        switch (part)
        {
            case FreeFormPart:
                form.Type = "free_form";
                break;
            case RestPart rest:
                (form.Type, form.Rest) = ("rest", PartText.Duration(rest.RestSeconds));
                break;
            case AccessoryPart:
                form.Type = "accessory";
                // #714: a hold planned without its load still asks for one, in kg.
                foreach (var line in Enumerable.Range(0, lines.Count).Where(line => !part.IsWarmup && units[line] is null && RenfoPlanner.IsLoadedHold(lines[line][0].Movement?.Name)))
                {
                    var (kg, pair) = (Quantity.Code(QuantityUnit.Kg), RenfoPlanner.IsHeldInEachHand(lines[line][0].Movement?.Name));
                    form.Qty.Add(new QuantityForm { Line = line, Unit = kg, Pair = pair });
                    form.MoreSets.Where(s => s.Line == line).ToList().ForEach(s => (s.Unit, s.Pair) = (kg, pair));
                }

                break;
            case AmrapPart amrap:
                form.Type = "amrap";
                form.DurationMin = WholeMinutes(amrap.DurationSeconds);
                // ADR 0049: a part of a plan has no score to show; validating it starts empty.
                if (amrap.Rounds is { } rounds)
                {
                    form.Rounds = Text(rounds);
                    form.ExtraReps = Text(amrap.ExtraReps ?? 0);
                    LastRoundOf(form, amrap, amrap.ExtraReps ?? 0, lines);
                }
                else
                {
                    (form.Rounds, form.ExtraReps) = (null, null);
                }

                break;
            case ForTimePart forTime:
                form.Type = "for_time";
                if (forTime.TimeCapSeconds is { } cap)
                {
                    form.CapMin = WholeMinutes(cap);
                }

                form.Outcome = forTime.Outcome switch { ForTimeOutcome.Finished => "finished", ForTimeOutcome.Capped => "capped", _ => null };
                if (forTime.TimeSeconds is { } time)
                {
                    (form.TimeMin, form.TimeSec) = MinutesSeconds(time);
                }

                form.RepsMissing = forTime.RepsMissing is { } missing ? Text(missing) : null;
                form.RepsAtCap = forTime.RepsAtCap is { } reps ? Text(reps) : null;
                break;
            case EmomPart emom:
                form.Type = "emom";
                form.IntervalSeconds = Text(emom.IntervalSeconds);
                form.IntervalCount = Text(emom.IntervalCount);
                form.TotalReps = emom.TotalReps is { } total ? Text(total) : null;
                break;
            case StrengthPart strength:
                form.Type = "strength";
                var lifts = strength.LiftIds();
                form.Lifts = [.. lifts.Select(id => (string?)id.ToString())];
                form.Sets = [.. lifts.SelectMany((id, l) => strength.SetsOf(id).Select(s => new SetForm { Lift = l, Reps = Text(s.Reps), Load = Kg(s.LoadKg), Warmup = s.IsWarmup, Failed = s.Failed, Reserve = s.RepsInReserve?.ToString(System.Globalization.CultureInfo.InvariantCulture), Percent = s.PrescribedPercent?.ToString(System.Globalization.CultureInfo.InvariantCulture) }))];
                if (strength.CapSeconds is { } forceCap)
                {
                    form.ForceCapMin = WholeMinutes(forceCap);
                }

                form.Note = strength.Note;
                break;
        }

        if (part.SourceKind == PartSource.Image)
        {
            (form.SourceText, form.SourceType) = (part.SourceText, form.Type);
        }

        return form;
    }

    /// <summary>
    /// The last round of a saved AMRAP as its tiles show it (#521): as saved; else "Tour complet" when its extra reps are
    /// 0; else one total, which stays one (ADR 0053).
    /// </summary>
    private static void LastRoundOf(PartForm form, AmrapPart amrap, int extraReps, IReadOnlyList<IReadOnlyList<PartMovement>> lines)
    {
        var (_, counts) = SessionInput.RoundCounts([.. lines.Select(sets => (IReadOnlyList<int>)[.. sets.Where(set => set is { RestSeconds: null, IsBuyIn: false }).Select(set => PartMovement.Count(set.Reps, set.Quantities.Select(q => (q.Unit, q.Value)))).Where(c => c > 0)])]);
        if (amrap.LastRoundReps is { } saved)
        {
            (form.LastRound, form.LastRoundState) = ([.. lines.Select((_, i) => i < saved.Length ? Text(saved[i]) : null)], "partial");
        }
        else if (counts.Any(c => c > 0))
        {
            form.LastRoundState = extraReps == 0 ? "full" : "total";
        }
    }

    /// <summary>The reps of a set, or the duration of a set of a rest line (#95, #561), as typed.</summary>
    private static string? RepsText(PartMovement set) =>
        set.RestSeconds is { } rest ? PartText.Duration(rest) : set.Reps is { } reps ? Text(reps) : null;

    private static (string Minutes, string Seconds) MinutesSeconds(int seconds) => (Text(seconds / 60), (seconds % 60).ToString("00", System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>A duration or cap as whole minutes, rounded down: one saved as 12:30 before #121 shows as 12.</summary>
    private static string WholeMinutes(int seconds) => Text(seconds / 60);

    private static string Text(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// The closed list of values of a standard quantity (#97): its standard values, and the value saved before when it
    /// is off the list; null when the value is typed.
    /// </summary>
    public static IReadOnlyList<decimal>? Allowed(MovementChoice movement, QuantityForm quantity)
    {
        if (Standards.For(movement.Implements, Quantity.FromCode(quantity.Unit)) is not { } kind)
        {
            return null;
        }

        var original = ParseNumber(quantity.Original);
        return original is { } kept && !Standards.Values(kind).Contains(kept) ? [.. Standards.Values(kind), kept] : Standards.Values(kind);
    }

    /// <summary>A number as typed with a comma or a point, or null.</summary>
    public static decimal? ParseNumber(string? text) =>
        decimal.TryParse(text?.Replace(',', '.'), System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : null;

    /// <summary>A quantity as the athlete would type it, with a decimal comma and no thousands separator.</summary>
    public static string Number(decimal value) => value.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"));


    /// <summary>A load as the athlete would type it, with a decimal comma.</summary>
    private static string Kg(decimal kg) => kg.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"));

    /// <summary>The values to check; a lift or a movement that is not in <paramref name="choices"/> counts as none.</summary>
    public PartFields ToFields(MovementChoices choices) => new(
        ChosenType,
        Description,
        DurationMin,
        null,
        Rounds,
        ExtraReps,
        ChosenType == PartType.Strength ? ForceCapMin : CapMin,
        null,
        Outcome switch { "finished" => ForTimeOutcome.Finished, "capped" => ForTimeOutcome.Capped, _ => null },
        TimeMin,
        TimeSec,
        RepsAtCap,
        IntervalSeconds,
        IntervalCount,
        [.. LiftList().Select(id => choices.Find(id) is { IsLift: true } lift ? (Guid?)lift.Id : null)],
        [.. Sets.Select(s => new SetFields(s.Reps, s.Load, s.Lift, s.Warmup, s.Failed, int.TryParse(s.Reserve, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var reserve) ? reserve : null, s.Percent))],
        Note,
        Times: Times,
        Warmup: Warmup,
        SourceText: SourceType is not null && SourceType == Type ? SourceText : null,
        TotalReps: TotalReps,
        FirstPrSearch: FirstPrSearch,
        BenchmarkKey: BenchmarkKey,
        BenchmarkVersion: BenchmarkVersion,
        TotalRound: TotalRound,
        RepsMissing: RepsMissing,
        BlockRounds: BlockRounds.Count == 0 && ChosenType == PartType.ForTime && !string.IsNullOrWhiteSpace(SoleRounds) ? [SoleRounds] : BlockRounds,
        Rest: Rest,
        FullRound: LastRoundState switch { "full" => true, "partial" => false, _ => null },
        Movements: [.. Movements.Select((id, i) => (Choice: choices.Find(id), Index: i)).Where(l => l.Choice is not null)
            .Select(l => Line(l.Choice!, l.Index))]);

    /// <summary>
    /// The quantities of a set as typed: its own (#120), then, in a Renfo, the one beside it, a duration with its load or a
    /// load with its duration (#746). An empty value means no quantity, whatever the unit. #476: a movement with no unit takes
    /// none, so a stale page or a value saved before cannot keep one. A Renfo line can be in time, whatever the movement, and
    /// carry a load beside it, as a weighted plank does.
    /// </summary>
    private List<QuantityFields> Quantities(MovementChoice movement, QuantityForm? q)
    {
        var inTime = ChosenType == PartType.Accessory;
        var second = Quantity.Code(QuantityUnit.Second);
        List<QuantityFields> fields = [];
        if (q is not null && (!movement.NoUnit || inTime && (q.Unit == second || q.ExtraUnit == second)) && !string.IsNullOrWhiteSpace(q.Value))
        {
            fields.Add(new QuantityFields(q.Unit, q.Value, q.Pair && movement.IsBell, Allowed(movement, q)));
        }

        if (q is not null && inTime && !string.IsNullOrWhiteSpace(q.ExtraValue) && !string.IsNullOrWhiteSpace(q.ExtraUnit))
        {
            fields.Add(new QuantityFields(q.ExtraUnit, q.ExtraValue, q.ExtraPair && movement.IsBell && q.ExtraUnit == Quantity.Code(QuantityUnit.Kg)));
        }

        return fields;
    }

    private LineFields Line(MovementChoice movement, int index)
    {
        var sets = LineSetsOf(index).Select(set => new LineSetFields(
            movement.TakesReps || movement.IsRest ? set.Reps : null,
            // #120: one quantity per set, and an empty value means no quantity, whatever the unit. #476: a movement with
            // no unit takes none, so a stale page or a value saved before cannot keep one. A Renfo line can be in time, whatever
            // the movement (#746).
            Quantities(movement, set.Quantity),
            set.Warmup)).ToList();
        return new LineFields(movement.Id, sets[0].Reps, sets[0].Quantities, movement.IsRest, [.. sets.Skip(1)], sets[0].Warmup, LastRoundAt(index), ChosenType == PartType.Amrap && BuyIn.Contains(index), ChosenType == PartType.Emom ? IntervalAt(index)?.Value : null, BlockAt(index));
    }
}

/// <summary>Why a missing movement was not added (#62).</summary>
public enum NewMovementError
{
    NameLength,
    Duplicate,
}

/// <summary>How long a movement line lasts in an EMOM done in turn (#743), as typed: "0:30", or whole minutes.</summary>
public sealed class LineIntervalForm
{
    public int Line { get; set; }

    public string? Value { get; set; }
}

/// <summary>The quantity of a movement line, as typed (#92); a null or empty <see cref="Unit"/> is "—", no unit (#120).</summary>
public sealed class QuantityForm
{
    public int Line { get; set; }

    public string? Unit { get; set; }

    public string? Value { get; set; }

    /// <summary>The "×2" toggle of a bell's kg quantity (#93).</summary>
    public bool Pair { get; set; }

    /// <summary>The value the quantity had when the session was saved, kept as a choice when off the list (#97).</summary>
    public string? Original { get; set; }

    /// <summary>The line's first set is a warm-up (ADR 0020).</summary>
    public bool Warmup { get; set; }

    /// <summary>
    /// The second quantity of a Renfo set (#746): a time with its load, or a load with its time. It rides with the set, so
    /// that moving or removing the line takes it along. Null when there is none; ignored outside a Renfo.
    /// </summary>
    public string? ExtraUnit { get; set; }

    public string? ExtraValue { get; set; }

    public bool ExtraPair { get; set; }
}

/// <summary>A movement read from a photo that the catalogue does not know (#427), as hidden fields.</summary>
public sealed class UnresolvedLine
{
    public string? Name { get; set; }

    /// <summary>The reps of each set, joined by "-" (21-15-9), as read.</summary>
    public string? Reps { get; set; }

    /// <summary>The single load in kg that was read, if any.</summary>
    public string? Load { get; set; }

    /// <summary>The ids of the movements an abbreviation with several meanings may stand for (#432), offered first.</summary>
    public List<string> Options { get; set; } = [];

    /// <summary>The catalogue movement chosen to replace it.</summary>
    public string? Pick { get; set; }

    public IReadOnlyList<int> RepList => [.. (Reps ?? "").Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(r => int.TryParse(r, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : 0)];

    public decimal? LoadValue => decimal.TryParse(Load, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), out var n) ? n : null;
}

/// <summary>A set of a movement line after its first (#138), as typed.</summary>
public sealed class LineSetForm
{
    /// <summary>The 0-based index of the set's line.</summary>
    public int Line { get; set; }

    public string? Reps { get; set; }

    /// <summary>The unit of the set's quantity; null or empty is "—".</summary>
    public string? Unit { get; set; }

    /// <summary>The "×2" toggle of a bell's kg quantity (#93).</summary>
    public bool Pair { get; set; }

    /// <summary>The line's unit and "×2" are chosen once (#173): the set takes those of the first set.</summary>
    public bool SharedUnit { get; set; }

    public string? Value { get; set; }

    /// <summary>The value the set had when the session was saved (#97).</summary>
    public string? Original { get; set; }

    public bool Warmup { get; set; }

    /// <summary>The second quantity of a Renfo set (#746), as on <see cref="QuantityForm"/>.</summary>
    public string? ExtraUnit { get; set; }

    public string? ExtraValue { get; set; }

    public bool ExtraPair { get; set; }
}

/// <summary>One Strength set of the form, as typed.</summary>
public sealed class SetForm
{
    /// <summary>The 0-based index of the set's lift among the part's lifts (#103).</summary>
    public int Lift { get; set; }

    public string? Reps { get; set; }

    public string? Load { get; set; }

    public bool Warmup { get; set; }

    /// <summary>Said in the run (#570): kept as it is when the session is corrected in the form.</summary>
    public bool Failed { get; set; }

    /// <summary>Said in the run after a set of the first-PR search (#571): kept as it is.</summary>
    public string? Reserve { get; set; }

    /// <summary>The % of 1RM prescribed (#745), as typed in the steps: kept as it is when the session is corrected in the form.</summary>
    public string? Percent { get; set; }
}

/// <summary>
/// The load proposed for a loaded hold (#714): its value, empty when there is nothing to work it out from, whether it
/// comes from a 1RM estimated from another lift, and where it comes from, in words.
/// </summary>
public sealed record HoldLoad(string Value, bool Estimated, string Hint);

/// <summary>
/// What the session form needs to show one part: its values, its 0-based index, the number of parts, its errors
/// (with <see cref="FormError.Part"/> already matched) and the movement catalogue.
/// </summary>
public sealed record PartFormView(PartForm Part, int Index, int Count, IReadOnlyList<FormError> Errors, MovementChoices Choices, Func<StandardKind, decimal>? Defaults = null, bool Planning = false, bool Proposed = false, Func<int, bool>? Drawable = null, bool FollowsDate = false, Func<int, HoldLoad?>? Holds = null)
{
    /// <summary>
    /// Line <paramref name="line"/> is a loaded hold of a planned Renfo (#714): it asks for its load alone, in kg, and
    /// tells the time to hold. One planned in seconds, without a load, stays an ordinary line.
    /// </summary>
    public bool IsLoadedHold(int line) => Planning && !Part.Warmup && Part.ChosenType == PartType.Accessory
        && RenfoPlanner.IsLoadedHold(Choices.Find(Part.Movements[line])?.Name)
        && Part.LineSetsOf(line).All(s => s.Quantity?.Unit == Quantity.Code(QuantityUnit.Kg));

    /// <summary>What a proposal gives this hold, and why; null in a form that proposes nothing.</summary>
    public HoldLoad? HoldOf(int line) => Holds?.Invoke(line);

    /// <summary>A random draw has something to put on line <paramref name="line"/> (#261).</summary>
    public bool CanDraw(int line) => Drawable?.Invoke(line) == true;

    /// <summary>The sum of the sets of the part's movement lines as typed (#520): what an EMOM's result starts with.</summary>
    public int Sum => SessionInput.SumOfSets(Part.ToFields(Choices));

    /// <summary>The prefix of the part's element ids: <c>p1</c> for the first part.</summary>
    public string Id => $"p{Index + 1}";

    public string Name => $"Parts[{Index}]";

    /// <summary>The value a new standard quantity starts with: the athlete's default (#97, #98).</summary>
    public decimal DefaultFor(StandardKind kind) => Defaults?.Invoke(kind) ?? kind switch
    {
        StandardKind.Box => Standards.DefaultBoxCm,
        StandardKind.Dumbbell => Standards.DefaultDumbbellKg,
        _ => Standards.DefaultKettlebellKg,
    };

    /// <summary>The id of the element an error points at, without the part prefix: <c>s2-load</c> for a set.</summary>
    public static string FieldOf(FormError error) => (error.Set, error.Line) switch
    {
        _ when error.Block is { } block => $"b{block + 1}-rounds",
        _ when error.Lift is { } lift => lift == 0 ? "lift" : $"lift{lift + 1}",
        ({ } set, null) => $"s{set + 1}-{error.Code switch { SessionError.SetRepsInvalid => "reps", SessionError.SetPercentInvalid => "pct", _ => "load" }}",
        (_, { } line) when error.Quantity is { } q => error.Code is SessionError.QuantityUnitRequired or SessionError.QuantityUnitRepeated
            ? $"mv{line + 1}{SetOfLine(error)}-q{q + 1}-unit"
            : $"mv{line + 1}{SetOfLine(error)}-q{q + 1}-value",
        (_, { } line) when error.Code == SessionError.MovementSetCountInvalid => $"mv{line + 1}-addset",
        (_, { } line) when error.Code == SessionError.MovementIntervalInvalid => $"mv{line + 1}-int",
        (_, { } line) when error.Code is SessionError.LastRoundInvalid or SessionError.LastRoundOverCount => $"lr{line + 1}",
        (_, { } line) => $"mv{line + 1}{SetOfLine(error)}-reps",
        _ => FieldOf(error.Code),
    };

    /// <summary>"-s2" for the second set of a movement line, nothing for its first.</summary>
    private static string SetOfLine(FormError error) => error.Set is { } set ? $"-s{set + 1}" : "";

    private static string FieldOf(SessionError error) => error switch
    {
        SessionError.DurationRequired or SessionError.DurationInvalid or SessionError.DurationOutOfRange => "dur-min",
        SessionError.RoundsInvalid or SessionError.ScoreRequired or SessionError.ScoreTooEarly => "rounds",
        SessionError.ExtraRepsInvalid or SessionError.LastRoundOverRound => "reps",
        SessionError.CapInvalid or SessionError.CapOutOfRange or SessionError.CappedWithoutCap => "cap-min",
        SessionError.CapRequired or SessionError.ForceCapInvalid or SessionError.ForceCapOutOfRange => "fcap-min",
        SessionError.OutcomeRequired or SessionError.OutcomeTooEarly => "out-finished",
        SessionError.TimeRequired or SessionError.TimeInvalid or SessionError.TimeOutOfRange or SessionError.TimeOverCap => "time-min",
        SessionError.RepsMissingRequired or SessionError.RepsMissingInvalid => "missing",
        SessionError.RepsAtCapInvalid => "capreps",
        SessionError.IntervalLengthRequired or SessionError.IntervalLengthInvalid => "len",
        SessionError.IntervalCountRequired or SessionError.IntervalCountInvalid => "count",
        SessionError.ResultRequired or SessionError.TotalRepsInvalid or SessionError.ResultTooEarly => "totalreps",
        SessionError.TypeRequired => "t-amrap",
        SessionError.TimesInvalid => "times",
        SessionError.PartRestInvalid => "rest",
        SessionError.LiftRequired => "lift",
        SessionError.SetCountInvalid => "addset",
        SessionError.NoteTooLong => "note",
        SessionError.MovementCountInvalid or SessionError.MinuteNotFilled or SessionError.TurnOverTotal => "mv",
        SessionError.MovementUnresolved => "unk",
        _ => "desc",
    };

    public SessionError? ErrorFor(string field) => Errors.Where(e => FieldOf(e) == field).Select(e => (SessionError?)e.Code).FirstOrDefault();
}

/// <summary>
/// A duration of a part: <c>time</c> is a minutes:seconds pair; <c>dur</c>, <c>cap</c> and <c>fcap</c> are whole
/// minutes in one box (#121).
/// </summary>
public sealed record DurationField(string Id, string Name, string Key, string? Minutes, string? Seconds, bool Optional, SessionError? Error)
{
    public bool WithSeconds => Key == "time";

    /// <summary>The bound property prefix: <c>DurationMin</c>, <c>CapMin</c>, <c>TimeMin</c> and their <c>Sec</c>.</summary>
    public string Property => Key switch
    {
        "fcap" => "ForceCap",
        "cap" => "Cap",
        "time" => "Time",
        _ => "Duration",
    };

    /// <summary>The resource key prefix of its label and hint: <c>Field.Duration</c>, <c>Field.Cap</c>, <c>Field.Time</c>.</summary>
    public string Text => Key switch
    {
        "fcap" => "Field.ForceCap",
        "cap" => "Field.Cap",
        "time" => "Field.Time",
        _ => "Field.Duration",
    };
}

/// <summary>
/// The one button of a movement line that still makes a round trip: <c>mv-edit-2-3</c> opens the picker that replaces
/// movement 3 of part 2 (#172). Everything else is done in the browser (session-form.js, ADR 0025).
/// </summary>
public static class PartActions
{
    public static void Apply(List<PartForm> parts, string action)
    {
        if (action.Split('-') is ["mv", "edit", var partNumber, var line] && Number(partNumber, parts.Count) is { } index
            && Number(line, parts[index].Movements.Count) is { } at)
        {
            var part = parts[index];
            part.AlignReps();
            part.Open[at] = true;
            (part.Replacing, part.Picking, part.Query, part.NewName) = (at, false, null, null);
            part.Add.Clear();
        }
    }

    /// <summary>A 1-based number from 1 to <paramref name="count"/>, as a 0-based index.</summary>
    private static int? Number(string text, int count) =>
        int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number) && number >= 1 && number <= count
            ? number - 1
            : null;
}

/// <summary>
/// The entry next to my first name on the board, as read for an EMOM (#490): the name as written, the total of reps,
/// the loads and the movements done in place of the board's.
/// </summary>
public sealed record ReadEntry(string Label, int? TotalReps, IReadOnlyList<decimal> Loads, IReadOnlyList<string> Adaptations);
