using Chalker.Domain;
using Chalker.Web.FigurePictograms;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// A saved session as the steps hold it (ADR 0054), in the shape of the script's own state (steps.js): each part as it shows
/// it, and the fields to send back when it is not touched.
/// </summary>
internal static class SessionSteps
{
    /// <summary>A movement line, as the script makes one from the tile chosen. <c>N</c>, <c>Seconds</c> and <c>Done</c> are as typed.</summary>
    internal sealed record Line(string Id, string Name, string Figure, string Count, string CountedIn, bool TakesReps, bool Machine, string N, string Seconds, string Load, string Value, bool Pair, string Kg, bool KgPair, string Done, bool Max)
    {
        /// <summary>How many times the same set is done (#769).</summary>
        public string Series { get; init; } = "1";

        /// <summary>What each number of a set is, "reps" or the code of a unit, when the sets are said one by one.</summary>
        public IReadOnlyList<string>? Cols { get; init; }

        public IReadOnlyList<Row>? Rows { get; init; }

        /// <summary>The rests of a rest line, in seconds, one per set; blank for a rest with no time.</summary>
        public IReadOnlyList<string>? Rests { get; init; }

        /// <summary>Whether a set of it was a warm-up: each row then has the mark (#770).</summary>
        public bool WarmSets { get; init; }

        /// <summary>The seconds of a movement of an EMOM done in turn whose sets are typed (#770).</summary>
        public string? Slot { get; init; }

        /// <summary>A loaded hold of a planned Renfo: it asks for its load alone, and tells the time to hold (#714).</summary>
        public bool Hold { get; init; }
    }

    /// <summary>One set: a number for each of the line's <see cref="Line.Cols"/>, blank for none. <c>Was</c> is what was saved, kept as a choice when it is off the list (#97).</summary>
    internal sealed record Row(IReadOnlyList<string> V, bool Pair, IReadOnlyList<string> Was, bool Warm);

    /// <summary>The lift of a block of a Force part, with the 1RM the page gives for it.</summary>
    internal sealed record Lift(string Id, string Name, string Figure, string Max, bool Estimated);

    /// <summary>Sets of a lift that are the same; what was said of them in the run goes with them, unseen.</summary>
    internal sealed record SetLine(string Sets, string Reps, string Pct, string Load, bool Failed, string? Reserve, bool Warm);

    internal sealed record Block(string Rounds, Lift? Lift, IReadOnlyList<object> Lines);

    internal sealed record Score(string Unit = "rounds", string Rounds = "0", string Last = "detail", string Extra = "", string Total = "", string Outcome = "finished", string Time = "", string Missing = "")
    {
        /// <summary>The reps done when the cap rang: the score of an older For Time, which keeps its meaning (#749, #770).</summary>
        public string? Done { get; init; }
    }

    internal sealed record Part(string Type)
    {
        public string Duration { get; init; } = "12";

        public string Times { get; init; } = "1";

        public bool WithBuyIn { get; init; }

        public IReadOnlyList<Line> BuyIn { get; init; } = [];

        public IReadOnlyList<Line> Lines { get; init; } = [];

        public bool WithCap { get; init; } = true;

        public string Cap { get; init; } = "15";

        public string Rest { get; init; } = "120";

        public bool Given { get; init; } = true;

        public string Text { get; init; } = "";

        public IReadOnlyList<Block> Blocks { get; init; } = [new("1", null, [])];

        /// <summary>A Renfo made of sets, not of rounds: each movement has one row per set (#769).</summary>
        public bool BySets { get; init; }

        /// <summary>The words beside the movements, or the note of a Force part; null when there are none (#770).</summary>
        public string? Words { get; init; }

        /// <summary>The warm-up mark, null when the page of the part does not offer it: on a Renfo, or where it was set.</summary>
        public bool? Warm { get; init; }

        /// <summary>The benchmark this part is an attempt of and its version, « Fran · Rx »; null for another part (#771).</summary>
        public string? Attempt { get; init; }

        public IReadOnlyList<string[]> Marks { get; init; } = [];

        /// <summary>Whether a set of a Force part was a warm-up.</summary>
        public bool WarmSets { get; init; }

        /// <summary>Whether the movements of an EMOM follow one another, each with its duration; else all are in each interval.</summary>
        public bool Turn { get; init; } = true;

        /// <summary>The seconds of an interval of an EMOM, and how many, when it is not one minute after another (#770).</summary>
        public string? Every { get; init; }

        public string Count { get; init; } = "";

        public Score Score { get; init; } = new();

        /// <summary>The fields of the session form, sent back as they are while the part is not touched.</summary>
        public IReadOnlyList<string[]> Fields { get; init; } = [];
    }

    /// <summary>The parts of a session, or null when the steps cannot show one of them yet: the long form then opens.</summary>
    public static IReadOnlyList<Part>? Of(Session session, MovementChoices choices, Func<MovementChoice, (string Max, bool Estimated)> maxOf, Func<SessionPart, string?> attemptOf)
    {
        var parts = session.Parts.OrderBy(p => p.Position).Select(p => PartOf(p, session.IsPlanned, choices, maxOf, attemptOf(p))).ToList();
        return parts.Contains(null) ? null : [.. parts.Select(p => p!)];
    }

    /// <summary>What a part was made from or for, which no page changes and each save gives back (#771).</summary>
    private static List<string[]> MarksOf(PartForm form)
    {
        var marks = new List<string[]>();
        void Mark(string name, string? value)
        {
            if (value is not null)
            {
                marks.Add([name, value]);
            }
        }

        Mark(nameof(form.SourceText), form.SourceText);
        Mark(nameof(form.SourceType), form.SourceType);
        Mark(nameof(form.BenchmarkKey), form.BenchmarkKey);
        Mark(nameof(form.BenchmarkVersion), form.BenchmarkVersion);
        Mark(nameof(form.FirstPrSearch), form.FirstPrSearch ? "true" : null);
        return marks;
    }

    private static Part? PartOf(SessionPart part, bool planned, MovementChoices choices, Func<MovementChoice, (string Max, bool Estimated)> maxOf, string? attempt)
    {
        var form = PartForm.From(part);
        var made = part switch
        {
            RestPart rest => new Part("rest") { Rest = Text(rest.RestSeconds) },
            FreeFormPart free => new Part("free_form") { Text = free.Description ?? "" },
            StrengthPart force => Force(force, choices, maxOf),
            _ => Wod(part, planned, form, choices),
        };
        return made is null ? null : made with
        {
            Words = part is StrengthPart { Note: var note } ? note : part is FreeFormPart ? null : part.Description,
            Warm = part.IsWarmup || part is AccessoryPart ? part.IsWarmup : null,
            Attempt = attempt,
            Marks = MarksOf(form),
            Fields = PartFormFields.Of(form),
        };
    }

    private static Part? Force(StrengthPart force, MovementChoices choices, Func<MovementChoice, (string Max, bool Estimated)> maxOf)
    {
        if (WholeMinutes(force.CapSeconds) is not { } minutes)
        {
            return null;
        }

        var blocks = new List<Block>();
        foreach (var id in force.LiftIds())
        {
            if (choices.Find(id.ToString()) is not { } lift)
            {
                return null;
            }

            var lines = new List<object>();
            SetLine? last = null;
            var count = 0;
            foreach (var set in force.SetsOf(id))
            {
                var one = new SetLine("1", Text(set.Reps), set.PrescribedPercent is { } percent ? Text(percent) : "", PartForm.Number(set.LoadKg), set.Failed, set.RepsInReserve is { } reserve ? Text(reserve) : null, set.IsWarmup);
                if (one == last)
                {
                    lines[^1] = one with { Sets = Text(++count) };
                    continue;
                }

                (last, count) = (one, 1);
                lines.Add(one);
            }

            var (max, estimated) = maxOf(lift);
            blocks.Add(new Block("1", new Lift(lift.Id.ToString(), lift.Name, FigurePictogram.SymbolOf(lift.Name), max, estimated), lines));
        }

        return new Part("strength") { Duration = minutes, Blocks = blocks, WarmSets = force.Sets.Any(s => s.IsWarmup) };
    }

    private static Part? Wod(SessionPart part, bool planned, PartForm form, MovementChoices choices)
    {
        var written = part.Lines();
        var saved = written.Select(sets => sets[0]).ToList();
        var alone = part is AmrapPart && saved.Count(m => !m.IsBuyIn) == 1;
        var bySets = part is AccessoryPart { BlockRounds: null, Times: 1 } && written.Any(sets => sets.Count > 1);
        var lines = written.Select((sets, i) => choices.Find(sets[0].MovementId.ToString()) is not { } movement ? null
            : movement.IsRest ? Blank(part, movement, "") with { Count = "rest", N = "0", Rests = [.. sets.Select(s => Text(s.RestSeconds))] }
            : planned && IsHold(part, sets, movement) ? HoldOf(part, sets, movement)
            : !bySets && !sets.Any(s => s.IsWarmup) && sets.All(s => Same(s, sets[0])) && LineOf(part, sets[0], movement, alone && sets.Count == 1 && !sets[0].IsBuyIn, form.LastRoundAt(i) ?? "") is { } line ? line with { Series = Text(sets.Count) }
            : Typed(part, sets, movement, form.LastRoundAt(i) ?? "")).ToList();
        // Older parts may be in words alone (#91).
        if ((lines.Count == 0 && part.Description is null) || lines.Contains(null))
        {
            return null;
        }

        var rounds = lines.Where((_, i) => !saved[i].IsBuyIn).Select(l => l!).ToList();
        switch (part)
        {
            case AmrapPart amrap when WholeMinutes(amrap.DurationSeconds) is { } minutes && (rounds.Count > 0 || lines.Count == 0):
                var buyIn = lines.Where((_, i) => saved[i].IsBuyIn).Select(l => l!).ToList();
                return new Part("amrap") { Duration = minutes, Times = Text(amrap.Times), WithBuyIn = buyIn.Count > 0, BuyIn = buyIn, Lines = rounds, Score = ScoreOf(amrap) };
            case EmomPart emom:
                var turn = InTurn(emom);
                var every = turn && emom.IntervalSeconds == 60 ? null : Text(emom.IntervalSeconds);
                return new Part("emom") { Duration = Text(emom.IntervalCount), Times = Text(emom.Times), Turn = turn, Every = every, Count = Text(emom.IntervalCount), Lines = rounds, Score = new(Total: Text(emom.TotalReps)) };
            case ForTimePart forTime when forTime.TimeCapSeconds is null || WholeMinutes(forTime.TimeCapSeconds) is not null:
                var capped = WholeMinutes(forTime.TimeCapSeconds);
                var score = new Score(Outcome: forTime.Outcome == ForTimeOutcome.Capped ? "capped" : "finished", Time: forTime.TimeSeconds is { } time ? PartText.Duration(time) : "", Missing: Text(forTime.RepsMissing)) { Done = forTime.RepsAtCap is { } reps ? Text(reps) : null };
                return new Part("for_time") { Times = Text(forTime.Times), WithCap = capped is not null, Cap = capped ?? "15", Blocks = BlocksOf(part, saved, rounds, "1"), Score = score };
            case AccessoryPart:
                return new Part("accessory") { Blocks = BlocksOf(part, saved, rounds, Text(part.Times)), BySets = bySets };
            default:
                return null;
        }
    }

    private static bool IsHold(SessionPart part, IReadOnlyList<PartMovement> sets, MovementChoice movement) => part is AccessoryPart { IsWarmup: false }
        && RenfoPlanner.IsLoadedHold(movement.Name) && sets.All(s => s.Reps is null && s.Quantities.All(q => q.Unit == QuantityUnit.Kg));

    private static Line HoldOf(SessionPart part, IReadOnlyList<PartMovement> sets, MovementChoice movement) => Blank(part, movement, "") with
    {
        Count = "kg",
        Cols = ["kg"],
        Hold = true,
        WarmSets = sets.Any(s => s.IsWarmup),
        Rows = [.. sets.Select(s =>
        {
            IReadOnlyList<string> load = [s.Quantities.FirstOrDefault() is { } kg ? PartForm.Number(kg.Value) : ""];
            return new Row(load, s.Quantities.FirstOrDefault()?.Pair ?? RenfoPlanner.IsHeldInEachHand(movement.Name), load, s.IsWarmup);
        })],
    };

    private static bool InTurn(SessionPart part) => part is EmomPart && part.Movements.Any(m => m.IntervalSeconds is not null);

    private static List<Block> BlocksOf(SessionPart part, List<PartMovement> saved, List<Line> lines, string sole) => part.BlockRounds is { } rounds
        ? [.. rounds.Select((count, b) => new Block(Text(count), null, [.. lines.Where((_, i) => saved[i].Block == b)]))]
        : [new Block(sole, null, [.. lines])];

    private static Score ScoreOf(AmrapPart amrap) => amrap switch
    {
        { Rounds: null } => new(),
        { LastRoundReps: not null } => new(Rounds: Text(amrap.Rounds)),
        // Reps and no round: the score was given as a number of reps, the only one a movement in max reps has.
        { Rounds: 0 } => new(Unit: "reps", Last: "total", Extra: Text(amrap.ExtraReps ?? 0), Total: Text(amrap.ExtraReps ?? 0)),
        _ => new(Rounds: Text(amrap.Rounds), Last: "total", Extra: Text(amrap.ExtraReps ?? 0)),
    };

    private static bool Same(PartMovement one, PartMovement other) => one.Reps == other.Reps
        && one.OrderedQuantities().Select(q => (q.Unit, q.Value, q.Pair)).SequenceEqual(other.OrderedQuantities().Select(q => (q.Unit, q.Value, q.Pair)));

    /// <summary>
    /// The sets of a movement one by one, each number in the unit it was saved in (#769); null for what the session form does
    /// not save either: two quantities on a set outside a Renfo.
    /// </summary>
    private static Line? Typed(SessionPart part, IReadOnlyList<PartMovement> sets, MovementChoice movement, string done)
    {
        var renfo = part is AccessoryPart;
        if (sets.Any(s => s.Quantities.Count > (renfo ? 2 : 1)))
        {
            return null;
        }

        static bool IsLoad(QuantityUnit unit) => unit is QuantityUnit.Kg or QuantityUnit.Cm;
        var blank = Blank(part, movement, done);
        var units = sets.SelectMany(s => s.OrderedQuantities()).Select(q => q.Unit).Distinct().OrderBy(IsLoad).Select(Quantity.Code).ToList();
        List<string> cols = [.. sets.Any(s => s.Reps is not null) || units.Count == 0 || units.All(u => u is "kg" or "cm") ? ["reps"] : Array.Empty<string>(), .. units];
        // The load the movement takes can be given where none was; a set outside a Renfo has one quantity.
        if (units.Count == 0 && blank.Load.Length > 0)
        {
            cols.Add(blank.Load == "box" ? "cm" : "kg");
        }
        else if (renfo && units is ["s"] && blank.Load != "box" && cols.Count == 1)
        {
            cols.Add("kg");
        }

        return blank with
        {
            Count = cols[0],
            Cols = cols,
            WarmSets = sets.Any(s => s.IsWarmup),
            Slot = InTurn(part) ? Text(sets[0].IntervalSeconds ?? 60) : null,
            Rows = [.. sets.Select(s =>
            {
                IReadOnlyList<string> numbers = [.. cols.Select(col => col == "reps" ? Text(s.Reps) : s.Quantities.FirstOrDefault(q => Quantity.Code(q.Unit) == col) is { } q ? PartForm.Number(q.Value) : "")];
                return new Row(numbers, s.Quantities.Any(q => q.Pair), numbers, s.IsWarmup);
            })],
        };
    }

    private static Line Blank(SessionPart part, MovementChoice movement, string done)
    {
        var counted = StepsFormModel.CountOf(movement);
        var (emom, renfo) = (InTurn(part), part is AccessoryPart);
        return new(movement.Id.ToString(), movement.Name, FigurePictogram.SymbolOf(movement.Name), "reps", counted, counted == "reps", counted == "cal" && !emom && !renfo, "10", renfo ? "45" : "60", StepsFormModel.LoadOf(movement) ?? "", "", false, "", false, done, false);
    }

    /// <summary>One movement as the steps count and load it; null when they have no field for what was saved: its sets are then typed (#769).</summary>
    private static Line? LineOf(SessionPart part, PartMovement saved, MovementChoice movement, bool alone, string done)
    {
        var line = Blank(part, movement, done);
        var load = line.Load;
        var (emom, renfo) = (InTurn(part), part is AccessoryPart);
        var amounts = saved.Quantities.Where(q => q.Unit is QuantityUnit.Cal or QuantityUnit.M or QuantityUnit.Second).ToList();
        var loads = saved.Quantities.Except(amounts).ToList();
        if (amounts.Count > 1 || loads.Count > 1 || amounts.Any(q => q.Value != decimal.Truncate(q.Value) || q.Value < 1) || (saved.Reps is not null && amounts.Count > 0))
        {
            return null;
        }

        var weight = loads.SingleOrDefault();
        if (weight is not null && (load.Length == 0 ? !renfo : weight.Unit != (load == "box" ? QuantityUnit.Cm : QuantityUnit.Kg) || (weight.Pair && load is not ("dumbbell" or "kettlebell"))))
        {
            return null;
        }

        if (amounts is [{ } amount])
        {
            var value = Text((int)amount.Value);
            if (amount.Unit != QuantityUnit.Second)
            {
                return emom || weight is not null ? null : line with { Count = amount.Unit == QuantityUnit.Cal ? "cal" : "m", N = value };
            }

            // Only a movement of a Renfo has both a time and a load (#746), which is then typed.
            return emom || (weight is not null && (!renfo || weight.Unit != QuantityUnit.Kg || load == "box")) || amount.Value is < PartMovement.MinRestSeconds or > PartMovement.MaxRestSeconds ? null
                : line with { Count = "s", Seconds = value, Kg = weight is null ? "" : PartForm.Number(weight.Value), KgPair = weight?.Pair == true };
        }

        if (weight is not null && load.Length == 0)
        {
            return null;
        }

        line = line with { Value = weight is null ? "" : PartForm.Number(weight.Value), Pair = weight?.Pair == true };
        return emom ? saved.Reps is null ? line with { Count = "s", Seconds = Text(saved.IntervalSeconds) } : null
            : saved.Reps is { } reps ? line with { N = Text(reps) }
            : alone ? line with { Max = true }
            : null;
    }

    private static string? WholeMinutes(int? seconds) => seconds is { } s && s % 60 == 0 ? Text(s / 60) : null;

    private static string Text(int? value) => value?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
}
