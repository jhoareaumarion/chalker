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
    internal sealed record Line(string Id, string Name, string Figure, string Count, string CountedIn, bool TakesReps, bool Machine, string N, string Seconds, string Load, string Value, bool Pair, string Kg, bool KgPair, string Done, bool Max);

    /// <summary>The lift of a block of a Force part, with the 1RM the page gives for it.</summary>
    internal sealed record Lift(string Id, string Name, string Figure, string Max, bool Estimated);

    /// <summary>Sets of a lift that are the same; what was said of them in the run goes with them, unseen.</summary>
    internal sealed record SetLine(string Sets, string Reps, string Pct, string Load, bool Failed, string? Reserve);

    internal sealed record Block(string Rounds, Lift? Lift, IReadOnlyList<object> Lines);

    internal sealed record Score(string Unit = "rounds", string Rounds = "0", string Last = "detail", string Extra = "", string Total = "", string Outcome = "finished", string Time = "", string Missing = "");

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

        public Score Score { get; init; } = new();

        /// <summary>The fields of the session form, sent back as they are while the part is not touched.</summary>
        public IReadOnlyList<string[]> Fields { get; init; } = [];
    }

    /// <summary>The parts of a session, or null when the steps cannot show one of them yet: the long form then opens.</summary>
    public static IReadOnlyList<Part>? Of(Session session, MovementChoices choices, Func<MovementChoice, (string Max, bool Estimated)> maxOf)
    {
        var parts = session.Parts.OrderBy(p => p.Position).Select(p => CanShow(p) ? PartOf(p, choices, maxOf) : null).ToList();
        return parts.Contains(null) ? null : [.. parts.Select(p => p!)];
    }

    /// <summary>What no step shows yet, on a part as a whole; each story of #754 takes lines away, #772 the last.</summary>
    private static bool CanShow(SessionPart part) =>
        // #769: sets on a movement, and rests among the movements.
        part.Movements.All(m => m is { SetPosition: 0, RestSeconds: null })
        // #770: warm-ups, words beside the movements, older EMOMs and scores, a part done several times.
        && !part.IsWarmup && !part.Movements.Any(m => m.IsWarmup)
        && (part is FreeFormPart || part.Description is null)
        && part is not StrengthPart { Note: not null }
        && !(part is StrengthPart { Sets: var sets } && sets.Any(s => s.IsWarmup))
        && part is not ForTimePart { RepsAtCap: not null }
        && (part is not EmomPart emom || (emom.IntervalSeconds == 60 && emom.Movements.Count > 0 && emom.Movements.All(m => m.IntervalSeconds is not null)))
        && (part.Times == 1 || part is AmrapPart or AccessoryPart { BlockRounds: null })
        // #771: what a part was made from or for.
        && part.BenchmarkKey is null && part.SourceKind != PartSource.Image && part is not StrengthPart { FirstPrSearch: true };

    private static Part? PartOf(SessionPart part, MovementChoices choices, Func<MovementChoice, (string Max, bool Estimated)> maxOf)
    {
        var form = PartForm.From(part);
        var made = part switch
        {
            RestPart rest => new Part("rest") { Rest = Text(rest.RestSeconds) },
            FreeFormPart free => new Part("free_form") { Text = free.Description ?? "" },
            StrengthPart force => Force(force, choices, maxOf),
            _ => Wod(part, form, choices),
        };
        return made is null ? null : made with { Fields = PartFormFields.Of(form) };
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
                var one = new SetLine("1", Text(set.Reps), set.PrescribedPercent is { } percent ? Text(percent) : "", PartForm.Number(set.LoadKg), set.Failed, set.RepsInReserve is { } reserve ? Text(reserve) : null);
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

        return new Part("strength") { Duration = minutes, Blocks = blocks };
    }

    private static Part? Wod(SessionPart part, PartForm form, MovementChoices choices)
    {
        var saved = part.Lines().Select(sets => sets[0]).ToList();
        var alone = part is AmrapPart && saved.Count(m => !m.IsBuyIn) == 1;
        var lines = saved.Select((m, i) => choices.Find(m.MovementId.ToString()) is { } movement ? LineOf(part, m, movement, alone && !m.IsBuyIn, form.LastRoundAt(i) ?? "") : null).ToList();
        if (lines.Count == 0 || lines.Contains(null))
        {
            return null;
        }

        var rounds = lines.Where((_, i) => !saved[i].IsBuyIn).Select(l => l!).ToList();
        switch (part)
        {
            case AmrapPart amrap when WholeMinutes(amrap.DurationSeconds) is { } minutes && rounds.Count > 0:
                var buyIn = lines.Where((_, i) => saved[i].IsBuyIn).Select(l => l!).ToList();
                return new Part("amrap") { Duration = minutes, Times = Text(amrap.Times), WithBuyIn = buyIn.Count > 0, BuyIn = buyIn, Lines = rounds, Score = ScoreOf(amrap) };
            case EmomPart emom:
                return new Part("emom") { Duration = Text(emom.IntervalCount), Lines = rounds, Score = new(Total: Text(emom.TotalReps)) };
            case ForTimePart forTime when forTime.TimeCapSeconds is null || WholeMinutes(forTime.TimeCapSeconds) is not null:
                var capped = WholeMinutes(forTime.TimeCapSeconds);
                var score = new Score(Outcome: forTime.Outcome == ForTimeOutcome.Capped ? "capped" : "finished", Time: forTime.TimeSeconds is { } time ? PartText.Duration(time) : "", Missing: Text(forTime.RepsMissing));
                return new Part("for_time") { WithCap = capped is not null, Cap = capped ?? "15", Blocks = BlocksOf(part, saved, rounds, "1"), Score = score };
            case AccessoryPart:
                return new Part("accessory") { Blocks = BlocksOf(part, saved, rounds, Text(part.Times)) };
            default:
                return null;
        }
    }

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

    /// <summary>One movement as the steps count and load it; null when they have no field for what was saved (#769).</summary>
    private static Line? LineOf(SessionPart part, PartMovement saved, MovementChoice movement, bool alone, string done)
    {
        var counted = StepsFormModel.CountOf(movement);
        var load = StepsFormModel.LoadOf(movement) ?? "";
        var (emom, renfo) = (part is EmomPart, part is AccessoryPart);
        var line = new Line(movement.Id.ToString(), movement.Name, FigurePictogram.SymbolOf(movement.Name), "reps", counted, counted == "reps", counted == "cal" && !emom && !renfo, "10", renfo ? "45" : "60", load, "", false, "", false, done, false);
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
