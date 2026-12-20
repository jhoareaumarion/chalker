using System.Globalization;

namespace Chalker.Domain;

/// <summary>What can be wrong with the session form. Codes, not sentences: the page picks the French text.</summary>
public enum SessionError
{
    DateRequired,
    DateInFuture,
    NotesTooLong,
    DescriptionRequired,
    TypeRequired,
    DescriptionTooLong,
    DurationRequired,
    DurationInvalid,
    DurationOutOfRange,
    RoundsInvalid,
    ExtraRepsInvalid,
    ScoreRequired,
    CapInvalid,
    CapOutOfRange,
    OutcomeRequired,
    CappedWithoutCap,
    TimeRequired,
    TimeInvalid,
    TimeOutOfRange,
    TimeOverCap,
    RepsMissingRequired,
    RepsMissingInvalid,
    RepsAtCapInvalid,
    IntervalLengthRequired,
    IntervalLengthInvalid,
    IntervalCountRequired,
    IntervalCountInvalid,
    ResultRequired,
    TotalRepsInvalid,
    PartCountInvalid,
    LiftRequired,
    SetCountInvalid,
    SetRepsInvalid,
    SetPercentInvalid,
    SetLoadRequired,
    SetLoadNotANumber,
    SetLoadTooPrecise,
    SetLoadOutOfRange,
    NoteTooLong,
    MovementCountInvalid,

    /// <summary>A movement read from a photo is still unknown (#427): raised by the form, which knows the unresolved lines.</summary>
    MovementUnresolved,
    DescriptionOrMovementsRequired,
    MovementRepsInvalid,
    QuantityUnitRequired,
    QuantityUnitRepeated,
    QuantityValueRequired,
    QuantityNotANumber,
    QuantityTooPrecise,
    QuantityOutOfRange,
    RestDurationInvalid,
    QuantityNotStandard,
    TimesInvalid,
    CapRequired,
    ForceCapInvalid,
    ForceCapOutOfRange,
    MovementSetCountInvalid,
    DateInPast,

    /// <summary>A tile of an AMRAP's last round is not a whole number (#521).</summary>
    LastRoundInvalid,

    /// <summary>A tile of an AMRAP's last round is above the count of its line (#521).</summary>
    LastRoundOverCount,

    /// <summary>The unfinished round of an AMRAP, typed as one total, holds a whole round or more (ADR 0053).</summary>
    LastRoundOverRound,

    /// <summary>An AMRAP's score typed for a session dated later (ADR 0049): it is entered once the session is past.</summary>
    ScoreTooEarly,

    /// <summary>A For Time's time or reps at the cap typed for a session dated later (ADR 0049).</summary>
    OutcomeTooEarly,

    /// <summary>An EMOM's result typed for a session dated later (ADR 0049), other than the sum of its sets it starts with.</summary>
    ResultTooEarly,

    /// <summary>The duration of a movement of an EMOM is not 0:10 to 10:00 (#743).</summary>
    MovementIntervalInvalid,

    /// <summary>Movements of an EMOM that share a minute do not fill it (#743).</summary>
    MinuteNotFilled,

    /// <summary>One turn of the movements of an EMOM is longer than the EMOM (#743).</summary>
    TurnOverTotal,

    /// <summary>The rounds of a block of a For Time are not 1 to 99 (#744).</summary>
    BlockRoundsInvalid,

    /// <summary>The duration of a rest between two parts is not 0:05 to 30:00 (#747).</summary>
    PartRestInvalid,

    /// <summary>Every part of the session is a rest (#747).</summary>
    OnlyRests,
}

/// <summary>
/// An error of the session form: of the session itself when <see cref="Part"/> is null, else of that part, and of
/// one of its Strength sets when <see cref="Set"/> is set, or of one of its movement lines when <see cref="Line"/> is
/// (all 0-based). With <see cref="Line"/>, <see cref="Set"/> names a set of the line after its first (#138).
/// <see cref="Block"/> names a block of rounds (#744).
/// </summary>
public sealed record FormError(int? Part, SessionError Code, int? Set = null, int? Line = null, int? Quantity = null, int? Lift = null, int? Block = null);

/// <summary>
/// One movement line as typed (#91, #92): a catalogue movement, its reps and its quantities. On a rest line (#95)
/// <see cref="Reps"/>, and that of each of <see cref="MoreSets"/> (#561), holds a set's duration, "1:00" or "1", and
/// quantities are ignored. <see cref="Reps"/> and
/// <see cref="Quantities"/> are those of the first set; <see cref="MoreSets"/> are the following ones (#138).
/// <see cref="LastRound"/> is what was done of the line in an AMRAP's last round (#521), as typed in its tile.
/// <see cref="BuyIn"/>: the line is done once before the rounds of an AMRAP (#750); ignored on another type.
/// <see cref="Interval"/>: how long the line lasts in an EMOM done in turn (#743), "0:30" or "1"; ignored on another type.
/// <see cref="Block"/>: the block of the line among <see cref="PartFields.BlockRounds"/>, from 0 (#744); ignored without it.
/// </summary>
public sealed record LineFields(Guid MovementId, string? Reps = null, IReadOnlyList<QuantityFields>? Quantities = null, bool IsRest = false, IReadOnlyList<LineSetFields>? MoreSets = null, bool Warmup = false, string? LastRound = null, bool BuyIn = false, string? Interval = null, int Block = 0);

/// <summary>One further set of a movement line as typed (#138).</summary>
public sealed record LineSetFields(string? Reps = null, IReadOnlyList<QuantityFields>? Quantities = null, bool Warmup = false);

/// <summary>One quantity of a movement line as typed (#92): a unit code, a value, and the pair toggle (#93), kept on kg only.</summary>
/// <remarks>
/// <see cref="Allowed"/> is the closed list of values for a standard quantity (#97): the standard values, plus a value
/// the line already had when it was saved; null when the value is typed.
/// </remarks>
public sealed record QuantityFields(string? Unit, string? Value, bool Pair = false, IReadOnlyList<decimal>? Allowed = null);

/// <summary>One Strength set as typed (#43), with the 0-based index of its lift among the part's lifts (#103).</summary>
public sealed record SetFields(string? Reps, string? Load, int Lift = 0, bool Warmup = false, bool Failed = false, int? RepsInReserve = null, string? Percent = null);

/// <summary>
/// One part of the session form, with every value as typed. Only the fields of <see cref="Type"/> are read; a part
/// with no type is refused (#78). <see cref="SourceText"/> is the text of the whiteboard block the part was read from
/// (#462), for a part still of the type it was read as; null for any other part. <see cref="FullRound"/> is the
/// "Tour incomplet / Tour complet" bar of an AMRAP (#521); null in a post from a page before it, and with
/// <see cref="TotalRound"/>, which says that the extra reps were typed as one total (ADR 0053).
/// <see cref="RepsMissing"/> is the score of a capped For Time (#749); <see cref="RepsAtCap"/>, the reps done, is posted by
/// a page from before it, and by the form for a score saved so. They never stand for one another.
/// <see cref="BenchmarkKey"/> and <see cref="BenchmarkVersion"/> are the mark of a part started from a benchmark (#601,
/// ADR 0047), carried by the form: kept only when the catalogue knows them and the part is of the benchmark's type.
/// <see cref="BlockRounds"/> are the rounds of each block of a For Time made of blocks (#744); null or empty without blocks, and
/// ignored on another type.
/// <see cref="Rest"/> is the duration of a rest between two parts (#747), "2:00" or "2"; ignored on another type.
/// </summary>
public sealed record PartFields(
    PartType? Type,
    string? Description,
    string? DurationMinutes = null,
    string? DurationSeconds = null,
    string? Rounds = null,
    string? ExtraReps = null,
    string? CapMinutes = null,
    string? CapSeconds = null,
    ForTimeOutcome? Outcome = null,
    string? TimeMinutes = null,
    string? TimeSeconds = null,
    string? RepsAtCap = null,
    string? IntervalSeconds = null,
    string? IntervalCount = null,
    IReadOnlyList<Guid?>? Lifts = null,
    IReadOnlyList<SetFields>? Sets = null,
    string? Note = null,
    IReadOnlyList<LineFields>? Movements = null,
    string? Times = null,
    bool Warmup = false,
    string? SourceText = null,
    string? TotalReps = null,
    bool? FullRound = null,
    bool FirstPrSearch = false,
    string? BenchmarkKey = null,
    string? BenchmarkVersion = null,
    bool TotalRound = false,
    string? RepsMissing = null,
    IReadOnlyList<string?>? BlockRounds = null,
    string? Rest = null);

/// <summary>The rules of the session form (#26, #31, #32, #33, #38, #43), on the values as typed.</summary>
public static class SessionInput
{
    /// <summary>The longest duration a part may have: 120:00 (#31, #32).</summary>
    public const int MaxDurationSeconds = 7200;

    /// <summary>A session has 1 to 10 parts (#38).</summary>
    public const int MaxParts = 10;

    /// <summary>The longest For Time result: 599:59 (#32).</summary>
    public const int MaxTimeSeconds = 35999;

    /// <summary>The largest count a score field accepts; the inputs allow five digits.</summary>
    public const int MaxCount = 99999;

    public sealed record Valid(DateOnly PerformedOn, TimeOnly PerformedAt, string? Notes, IReadOnlyList<SessionPart> Parts, bool Planned = false, int? Rpe = null);

    /// <summary>
    /// Checks the date and time (not after <paramref name="now"/>, ADR 0018), the notes (up to 2000 characters)
    /// and every part under the rules of its type. Line breaks arrive as CRLF from a browser and are kept as LF, so
    /// one line break counts as one character. Blank optional fields become null.
    /// A plan (#204, ADR 0029) is dated the day of <paramref name="now"/> or later instead, at any time. With <paramref name="canPlan"/>, a
    /// date and time after <paramref name="now"/> make a plan instead of being refused (#257).
    /// A plan has no score yet (ADR 0049): its AMRAP, For Time and EMOM parts are saved without one, and a score typed
    /// for it is refused rather than dropped. A done session has the score of every such part.
    /// </summary>
    public static (Valid? Value, IReadOnlyList<FormError> Errors) Validate(DateTime? performed, string? notes, IReadOnlyList<PartFields> parts, DateTime now, bool planned = false, bool canPlan = false, BenchmarkCatalogue? benchmarks = null)
    {
        var errors = new List<FormError>();
        planned |= canPlan && performed > now;

        if (performed is null)
        {
            errors.Add(new(null, SessionError.DateRequired));
        }
        else if (!planned && performed > now)
        {
            errors.Add(new(null, SessionError.DateInFuture));
        }
        else if (planned && performed.Value.Date < now.Date)
        {
            errors.Add(new(null, SessionError.DateInPast));
        }

        if (parts.Count is 0 or > MaxParts)
        {
            errors.Add(new(null, SessionError.PartCountInvalid));
        }

        if (parts.Count > 0 && parts.All(p => p.Type == PartType.Rest))
        {
            errors.Add(new(null, SessionError.OnlyRests));
        }

        // #791, ADR 0054: an older format that has an equivalent today is saved as it.
        parts = OlderFormats.Converted(parts, benchmarks);

        var validParts = new List<SessionPart>();
        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i].Type is null)
            {
                errors.Add(new(i, SessionError.TypeRequired));
                continue;
            }

            var wod = parts[i].Type is PartType.Amrap or PartType.ForTime or PartType.Emom or PartType.Accessory;
            var lines = wod ? parts[i].Movements ?? [] : [];
            var buyIn = 0;
            if (parts[i].Type == PartType.Amrap && lines.Any(l => l.BuyIn))
            {
                // #750: the buy-in comes before the rounds; the form keeps its lines first.
                lines = [.. lines.OrderBy(l => !l.BuyIn)];
                buyIn = lines.Count(l => l.BuyIn);
            }

            List<int> blocks = [];
            if (parts[i].Type is PartType.ForTime or PartType.Accessory && parts[i].BlockRounds is { Count: > 0 } asked)
            {
                // #744, #746: the lines come block by block; the form keeps them so.
                lines = [.. lines.OrderBy(l => BlockOf(l, asked.Count))];
                blocks = [.. lines.Select(l => BlockOf(l, asked.Count))];
            }

            // The rounds of the one block of a Renfo, which is saved as the count of its rounds (#746).
            int? singleBlock = null;

            // Rest lines alone do not describe a WOD (#95), nor does a buy-in (#750).
            var hasLines = lines.Skip(buyIn).Any(l => !l.IsRest);
            var (part, partErrors) = parts[i].Type switch
            {
                PartType.Strength => Strength(parts[i]),
                PartType.Amrap => Amrap(parts[i] with { Movements = lines }, hasLines, planned),
                _ => Wrap(ValidatePart(parts[i], hasLines, planned)),
            };

            // ADR 0049: a score is a result, which a plan has not yet; refused rather than dropped.
            if (planned && TypedTooEarly(parts[i]) is { } early)
            {
                partErrors.Add(new(null, early));
                part = null;
            }

            if (wod)
            {
                // #60, #91: up to 15 lines, the same movement allowed on several; the caller passes only ids it
                // found in the catalogue. Reps are optional, 1 to 999.
                if (lines.Count > PartMovement.MaxPerPart)
                {
                    partErrors.Add(new(null, SessionError.MovementCountInvalid));
                }

                var valid = new List<(Guid, IReadOnlyList<(int?, IReadOnlyList<(QuantityUnit, decimal, bool)>, bool, int?)>)>();
                for (var l = 0; l < lines.Count; l++)
                {
                    LineSetFields[] sets = [new(lines[l].Reps, lines[l].Quantities, lines[l].Warmup), .. lines[l].MoreSets ?? []];
                    if (sets.Length > PartMovement.MaxSets)
                    {
                        partErrors.Add(new(null, SessionError.MovementSetCountInvalid, Line: l));
                    }

                    valid.Add((lines[l].MovementId, [.. sets.Select((set, s) => lines[l].IsRest ? RestSet(set, l, s, partErrors) : LineSet(set, l, s, partErrors))]));
                }

                var intervals = parts[i].Type == PartType.Emom ? Intervals(lines, (part as EmomPart)?.TotalSeconds, partErrors) : null;
                // A For Time of words only can be in rounds too (#791): one block, with no line.
                var inWords = parts[i] is { Type: PartType.ForTime, BlockRounds.Count: 1 } && lines.Count == 0;
                var (blockRounds, inBlocks, times) = blocks.Count > 0 || inWords ? BlockRounds(parts[i].BlockRounds!, blocks, partErrors, parts[i].Type == PartType.Accessory) : (null, null, null);
                if (partErrors.Count > 0)
                {
                    part = null;
                }
                else
                {
                    part?.ListMovements(valid, buyIn, intervals, blockRounds, inBlocks);
                    singleBlock = times;
                }
            }

            // #101: every type but Free-form and a rest is done 1 to 10 times; blank is once. Its error comes first, as its field.
            if (parts[i].Type is not (PartType.FreeForm or PartType.Rest))
            {
                var timesText = parts[i].Times?.Trim() ?? "";
                if (singleBlock is { } rounds && part is not null)
                {
                    part.Repeat(rounds);
                }
                else if (timesText.Length == 0 || part?.BlockRounds is not null)
                {
                    // A part made of blocks is done once: its rounds are those of its blocks (ADR 0053).
                    part?.Repeat(1);
                }
                else if (Whole(timesText, out var times) && times is >= 1 and <= SessionPart.MaxTimes)
                {
                    part?.Repeat(times);
                }
                else
                {
                    partErrors.Insert(0, new(null, SessionError.TimesInvalid));
                    part = null;
                }
            }

            // ADR 0020: any type but Free-form and a rest keeps the flag; only Strength and Renfo act on it (ADR 0028).
            if (parts[i].Warmup && parts[i].Type is not (PartType.FreeForm or PartType.Rest))
            {
                part?.MarkWarmup();
            }

            // #462, ADR 0041: a part read from a photo keeps the block's text as read, whatever was edited since.
            if (SourceText(parts[i].SourceText) is { } read)
            {
                part?.ReadFromImage(read);
            }

            // #601, ADR 0047: the mark travels with the part; a type changed since, or a key the catalogue lost, drops it.
            if (part is not null && benchmarks?.Find(parts[i].BenchmarkKey) is { } benchmark
                && BenchmarkCatalogue.LevelFromCode(parts[i].BenchmarkVersion) is { } level && benchmark.Fits(part))
            {
                part.MarkAttempt(benchmark, level);
            }

            errors.AddRange(partErrors.Select(e => e with { Part = i }));
            if (part is not null)
            {
                validParts.Add(part);
            }
        }

        // The notes come after the parts on the form (#79), and so do their errors.
        var notesText = Clean(notes);
        if (notesText?.Length > Session.NotesMaxLength)
        {
            errors.Add(new(null, SessionError.NotesTooLong));
        }

        return errors.Count > 0
            ? (null, errors)
            : (new Valid(DateOnly.FromDateTime(performed!.Value), new TimeOnly(performed.Value.Hour, performed.Value.Minute), notesText, validParts, planned), errors);
    }

    private static int BlockOf(LineFields line, int count) => Math.Clamp(line.Block, 0, count - 1);

    /// <summary>
    /// The rounds of the blocks that have a line, and the block of each line among them (#744): a block left without a line
    /// is dropped. One block of one round is a part like any other, saved without blocks. So is the one block of a Renfo
    /// (#746), a Renfo having always counted its rounds in <see cref="SessionPart.Times"/>: they come back as
    /// <c>Times</c> when there are at most <see cref="SessionPart.MaxTimes"/>.
    /// </summary>
    private static (short[]? Rounds, IReadOnlyList<int>? Blocks, int? Times) BlockRounds(IReadOnlyList<string?> typed, List<int> blocks, List<FormError> errors, bool renfo)
    {
        List<int> kept = blocks.Count == 0 ? [0] : [.. blocks.Distinct()];
        var rounds = new List<short>();
        foreach (var block in kept)
        {
            if (Whole(typed[block]?.Trim() ?? "", out var count) && count is >= 1 and <= SessionPart.MaxBlockRounds)
            {
                rounds.Add((short)count);
            }
            else
            {
                errors.Add(new(null, SessionError.BlockRoundsInvalid, Block: block));
            }
        }

        if (errors.Count > 0)
        {
            return (null, null, null);
        }

        if (renfo && rounds is [var only and <= SessionPart.MaxTimes])
        {
            return (null, null, only);
        }

        return rounds is [1] ? (null, null, null) : ([.. rounds], [.. blocks.Select(block => kept.IndexOf(block))], null);
    }

    /// <summary>
    /// The fields of a planned AMRAP, For Time or EMOM part as the form would post them, with no score (ADR 0049): what
    /// its score is checked against, and what pre-fills it.
    /// </summary>
    public static PartFields PlannedFields(SessionPart planned)
    {
        static string? Text(int? value) => value?.ToString(CultureInfo.InvariantCulture);
        static IReadOnlyList<QuantityFields> Quantities(PartMovement set) =>
            [.. set.OrderedQuantities().Select(q => new QuantityFields(Quantity.Code(q.Unit), q.Value.ToString("0.##", CultureInfo.InvariantCulture), q.Pair))];
        var (type, duration, cap) = planned switch
        {
            AmrapPart amrap => (PartType.Amrap, (int?)amrap.DurationSeconds, (int?)null),
            ForTimePart forTime => (PartType.ForTime, null, forTime.TimeCapSeconds),
            EmomPart => (PartType.Emom, null, null),
            _ => throw new ArgumentException($"A {planned.GetType().Name} has no score.", nameof(planned)),
        };
        var emom = planned as EmomPart;
        return new PartFields(
            type,
            planned.Description,
            DurationMinutes: Text(duration / 60),
            DurationSeconds: Text(duration % 60),
            CapMinutes: Text(cap / 60),
            CapSeconds: Text(cap % 60),
            IntervalSeconds: Text(emom?.IntervalSeconds),
            IntervalCount: Text(emom?.IntervalCount),
            Movements: [.. planned.Lines().Select(line => new LineFields(
                line[0].MovementId,
                Text(line[0].Reps),
                Quantities(line[0]),
                IsRest: line[0].RestSeconds is not null,
                MoreSets: [.. line.Skip(1).Select(set => new LineSetFields(Text(set.Reps), Quantities(set)))],
                BuyIn: line[0].IsBuyIn,
                Block: line[0].Block))],
            Times: Text(planned.Times),
            BenchmarkKey: planned.BenchmarkKey,
            BlockRounds: planned.BlockRounds is { } rounds ? [.. rounds.Select(count => Text((int)count))] : null);
    }

    /// <summary>
    /// Checks the score of a planned AMRAP, For Time or EMOM part done in a run (ADR 0049) under the rules of the form:
    /// <paramref name="score"/> gives only the score fields, and the last round of each line in its
    /// <see cref="PartFields.Movements"/>; everything else is the part as planned. Returns a part of the same type
    /// holding the score, or the errors.
    /// </summary>
    public static (SessionPart? Scored, IReadOnlyList<FormError> Errors) Score(SessionPart planned, PartFields score)
    {
        var plan = PlannedFields(planned);
        var fields = plan with
        {
            Rounds = score.Rounds,
            ExtraReps = score.ExtraReps,
            FullRound = score.FullRound,
            Outcome = score.Outcome,
            TimeMinutes = score.TimeMinutes,
            TimeSeconds = score.TimeSeconds,
            RepsMissing = score.RepsMissing,
            RepsAtCap = score.RepsAtCap,
            TotalReps = score.TotalReps,
            Movements = [.. plan.Movements!.Select((line, l) => line with { LastRound = score.Movements?.ElementAtOrDefault(l)?.LastRound })],
        };
        var hasLines = fields.Movements.Any(l => l is { IsRest: false, BuyIn: false });
        var (part, errors) = fields.Type == PartType.Amrap ? Amrap(fields, hasLines, unscored: false) : Wrap(ValidatePart(fields, hasLines, unscored: false));
        return errors.Count > 0 ? (null, errors) : (part, errors);
    }

    /// <summary>
    /// The length of a rest line (#95) or of a rest between two parts (#747), typed "m:ss" or as whole minutes: null when blank, 0 when invalid or outside
    /// 0:05 to 30:00, else the seconds.
    /// </summary>
    internal static int? RestDuration(string? text) => LineDuration(text, PartMovement.MinRestSeconds, PartMovement.MaxRestSeconds);

    /// <summary>A duration typed on a line, "m:ss" or whole minutes: null when blank, 0 when invalid or out of bounds.</summary>
    private static int? LineDuration(string? text, int min, int max)
    {
        var trimmed = text?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            return null;
        }

        var parts = trimmed.Split(':');
        var seconds = parts.Length switch
        {
            1 => Whole(parts[0], out var m) && parts[0].Length > 0 ? m * 60 : -1,
            2 => Whole(parts[0], out var mm) && parts[1].Length == 2 && Whole(parts[1], out var ss) && ss < 60 ? (mm * 60) + ss : -1,
            _ => -1,
        };
        return seconds >= min && seconds <= max ? seconds : 0;
    }

    /// <summary>
    /// The durations of the lines of an EMOM done in turn (#743, ADR 0053), in order, null on a rest, which has its own; null
    /// for the whole when no line has one: its lines are then what is done in each interval. A line without one lasts a
    /// minute. Movements that share a minute fill it, and the EMOM is at least one turn.
    /// </summary>
    private static IReadOnlyList<int?>? Intervals(IReadOnlyList<LineFields> lines, int? totalSeconds, List<FormError> errors)
    {
        if (lines.All(l => l.IsRest || string.IsNullOrWhiteSpace(l.Interval)))
        {
            return null;
        }

        var seconds = lines.Select(l => (l.IsRest ? RestDuration(l.Reps) : LineDuration(l.Interval, PartMovement.MinIntervalSeconds, PartMovement.MaxIntervalSeconds)) ?? 60).ToList();
        var wrong = Enumerable.Range(0, lines.Count).Where(l => seconds[l] == 0).ToList();
        if (wrong.Count > 0)
        {
            // A rest out of bounds already has its error.
            errors.AddRange(wrong.Where(l => !lines[l].IsRest).Select(l => new FormError(null, SessionError.MovementIntervalInvalid, Line: l)));
        }
        else if (!FillMinutes(seconds))
        {
            errors.Add(new(null, SessionError.MinuteNotFilled));
        }
        else if (seconds.Sum() > totalSeconds)
        {
            errors.Add(new(null, SessionError.TurnOverTotal));
        }

        return [.. lines.Select((l, i) => l.IsRest ? (int?)null : seconds[i])];
    }

    /// <summary>Whether movements done in turn fill whole minutes: one shorter than a minute shares it with its neighbours. Mirrored by steps.js.</summary>
    private static bool FillMinutes(IEnumerable<int> seconds)
    {
        var into = 0;
        foreach (var length in seconds)
        {
            // Nothing that starts within a minute goes past its end.
            if (into > 0 && into + length > 60)
            {
                return false;
            }

            into = (into + length) % 60;
        }

        return into == 0;
    }

    /// <summary>
    /// Set <paramref name="set"/> of rest line <paramref name="line"/> (#95, #561): its optional duration, typed in its
    /// reps field; quantities and the warm-up mark are ignored. The error of a set after the first carries its index.
    /// </summary>
    private static (int?, IReadOnlyList<(QuantityUnit, decimal, bool)>, bool, int?) RestSet(LineSetFields fields, int line, int set, List<FormError> errors)
    {
        var rest = RestDuration(fields.Reps);
        if (rest is 0)
        {
            errors.Add(new(null, SessionError.RestDurationInvalid, set == 0 ? null : set, line));
        }

        return (null, [], false, rest is > 0 ? rest : null);
    }

    /// <summary>
    /// Set <paramref name="set"/> of line <paramref name="line"/> (#138): optional reps, 1 to 999, and its quantities.
    /// Errors of the sets after the first carry their index.
    /// </summary>
    private static (int?, IReadOnlyList<(QuantityUnit, decimal, bool)>, bool, int?) LineSet(LineSetFields fields, int line, int set, List<FormError> errors)
    {
        var found = new List<FormError>();
        var repsText = fields.Reps?.Trim() ?? "";
        int? reps = null;
        if (repsText.Length > 0)
        {
            if (Whole(repsText, out var r) && r is >= 1 and <= PartMovement.MaxReps)
            {
                reps = r;
            }
            else
            {
                found.Add(new(null, SessionError.MovementRepsInvalid, Line: line));
            }
        }

        var quantities = Quantities(fields.Quantities ?? [], line, found);
        errors.AddRange(found.Select(e => set == 0 ? e : e with { Set = set }));
        return (reps, quantities, fields.Warmup, null);
    }

    /// <summary>
    /// The quantities of line <paramref name="line"/> (#92): each a unit among <see cref="Quantity.Units"/>, at most
    /// once per line, and a value under <see cref="Quantity.Parse"/>. Errors carry the line and quantity indexes.
    /// </summary>
    private static List<(QuantityUnit, decimal, bool)> Quantities(IReadOnlyList<QuantityFields> fields, int line, List<FormError> errors)
    {
        var valid = new List<(QuantityUnit, decimal, bool)>();
        var seen = new HashSet<QuantityUnit>();
        for (var q = 0; q < fields.Count; q++)
        {
            var unit = Quantity.FromCode(fields[q].Unit);
            if (unit is null)
            {
                errors.Add(new(null, SessionError.QuantityUnitRequired, Line: line, Quantity: q));
            }
            else if (!seen.Add(unit.Value))
            {
                errors.Add(new(null, SessionError.QuantityUnitRepeated, Line: line, Quantity: q));
                unit = null;
            }

            var text = fields[q].Value?.Trim() ?? "";
            if (text.Length == 0)
            {
                errors.Add(new(null, SessionError.QuantityValueRequired, Line: line, Quantity: q));
                continue;
            }

            var (value, problem) = Quantity.Parse(text, unit ?? QuantityUnit.M);
            if (problem is { } p)
            {
                var code = p switch
                {
                    Kilograms.Problem.NotANumber => SessionError.QuantityNotANumber,
                    Kilograms.Problem.TooPrecise => SessionError.QuantityTooPrecise,
                    _ => SessionError.QuantityOutOfRange,
                };
                errors.Add(new(null, code, Line: line, Quantity: q));
            }
            else if (fields[q].Allowed is { } allowed && !allowed.Contains(value))
            {
                errors.Add(new(null, SessionError.QuantityNotStandard, Line: line, Quantity: q));
            }
            else if (unit is { } u)
            {
                valid.Add((u, value, fields[q].Pair && u == QuantityUnit.Kg));
            }
        }

        return valid;
    }

    private static (SessionPart? Part, List<FormError> Errors) Wrap((SessionPart? Part, List<SessionError> Errors) result) =>
        (result.Part, [.. result.Errors.Select(e => new FormError(null, e))]);

    /// <summary>
    /// Force (#43, #103): a required cap (0:01 to 120:00), one or more lifts (the caller passes only ids it found
    /// among the lifts), each with at least one set, 20 sets in all, of reps (1 to 100) and load (0 to 500 kg, up to
    /// 2 decimals), then an optional note of up to 300 characters.
    /// </summary>
    private static (SessionPart? Part, List<FormError> Errors) Strength(PartFields fields)
    {
        var errors = new List<FormError>();
        var capErrors = new List<SessionError>();
        var cap = Duration(fields.CapMinutes, fields.CapSeconds, required: true, SessionError.CapRequired, SessionError.ForceCapInvalid, SessionError.ForceCapOutOfRange, MaxDurationSeconds, capErrors);
        errors.AddRange(capErrors.Select(e => new FormError(null, e)));

        var lifts = fields.Lifts is { Count: > 0 } given ? given : [null];
        var sets = fields.Sets ?? [];
        for (var l = 0; l < lifts.Count; l++)
        {
            if (lifts[l] is null)
            {
                errors.Add(new(null, SessionError.LiftRequired, Lift: l));
            }
        }

        if (sets.Count is 0 or > StrengthPart.MaxSets || Enumerable.Range(0, lifts.Count).Any(l => !sets.Any(s => s.Lift == l)))
        {
            errors.Add(new(null, SessionError.SetCountInvalid));
        }

        var valid = new List<(Guid, int Reps, decimal LoadKg)>();
        var warmups = new HashSet<int>();
        var failed = new HashSet<int>();
        var reserves = new Dictionary<int, int>();
        var percents = new Dictionary<int, int>();
        for (var i = 0; i < sets.Count; i++)
        {
            var repsText = sets[i].Reps?.Trim() ?? "";
            var repsOk = repsText.Length > 0 && Whole(repsText, out var reps) && reps is >= 1 and <= StrengthSet.MaxReps;
            if (!repsOk)
            {
                errors.Add(new(null, SessionError.SetRepsInvalid, i));
            }

            // The % of 1RM prescribed (#745) may be left out; typed, it is a whole number from 1 to 150.
            var percentText = sets[i].Percent?.Trim() ?? "";
            var percent = 0;
            var percentOk = percentText.Length == 0 || (Whole(percentText, out percent) && percent is >= StrengthSet.MinPercent and <= StrengthSet.MaxPercent);
            if (!percentOk)
            {
                errors.Add(new(null, SessionError.SetPercentInvalid, i));
            }

            var loadText = sets[i].Load?.Trim() ?? "";
            var (load, problem) = loadText.Length == 0 ? (0, (Kilograms.Problem?)null) : Kilograms.Parse(loadText, allowZero: true);
            var loadError = loadText.Length == 0 ? SessionError.SetLoadRequired : problem switch
            {
                Kilograms.Problem.NotANumber => SessionError.SetLoadNotANumber,
                Kilograms.Problem.OutOfRange => SessionError.SetLoadOutOfRange,
                Kilograms.Problem.TooPrecise => SessionError.SetLoadTooPrecise,
                _ => (SessionError?)null,
            };
            if (loadError is { } e)
            {
                errors.Add(new(null, e, i));
            }

            var lift = sets[i].Lift >= 0 && sets[i].Lift < lifts.Count ? lifts[sets[i].Lift] : null;
            if (repsOk && percentOk && loadError is null && lift is { } id)
            {
                if (percentText.Length > 0)
                {
                    percents[valid.Count] = percent;
                }

                if (sets[i].Warmup)
                {
                    warmups.Add(valid.Count);
                }

                if (sets[i].Failed)
                {
                    failed.Add(valid.Count);
                }

                if (sets[i].RepsInReserve is >= 0 and <= FirstPrSearch.MaxReserve and var reserve)
                {
                    reserves[valid.Count] = reserve;
                }

                valid.Add((id, int.Parse(repsText, CultureInfo.InvariantCulture), load));
            }
        }

        var note = Clean(fields.Note);
        if (note?.Length > StrengthPart.NoteMaxLength)
        {
            errors.Add(new(null, SessionError.NoteTooLong));
        }

        return errors.Count > 0 ? (null, errors) : (new StrengthPart(valid, cap!.Value, note, warmups, failed, fields.FirstPrSearch, reserves, percents), errors);
    }

    /// <summary>
    /// The error of a score typed in a part of a plan (ADR 0049), or null. The "Tour incomplet / Tour complet" bar and
    /// the For Time outcome are choices the form always posts, not a score; nor are the 0 an AMRAP's fields start with,
    /// and an EMOM's result equal to the sum of its sets, which the form pre-fills it with.
    /// </summary>
    private static SessionError? TypedTooEarly(PartFields fields)
    {
        static bool Typed(string? text) => !string.IsNullOrWhiteSpace(text);
        static bool Counted(string? text) => Typed(text) && text!.Trim().TrimStart('0').Length > 0;
        return fields.Type switch
        {
            PartType.Amrap when Counted(fields.Rounds) || Counted(fields.ExtraReps) || (fields.Movements ?? []).Any(l => Counted(l.LastRound)) => SessionError.ScoreTooEarly,
            PartType.ForTime when Typed(fields.TimeMinutes) || Typed(fields.TimeSeconds) || Typed(fields.RepsMissing) || Typed(fields.RepsAtCap) => SessionError.OutcomeTooEarly,
            PartType.Emom when Typed(fields.TotalReps)
                && (!string.IsNullOrWhiteSpace(fields.BenchmarkKey) || fields.TotalReps!.Trim() != SumOfSets(fields).ToString(CultureInfo.InvariantCulture)) => SessionError.ResultTooEarly,
            _ => null,
        };
    }

    /// <summary>
    /// Checks one part; the errors come in the order of the fields on the form. A WOD part with movement lines
    /// (<paramref name="hasLines"/>) does not need its text (#91). The part of a plan (<paramref name="unscored"/>) has
    /// no score to read.
    /// </summary>
    private static (SessionPart? Part, List<SessionError> Errors) ValidatePart(PartFields fields, bool hasLines, bool unscored)
    {
        var errors = new List<SessionError>();
        switch (fields.Type)
        {
            case PartType.ForTime:
                return ForTime(fields, hasLines, unscored, errors);

            case PartType.Emom:
                return Emom(fields, hasLines, unscored, errors);

            case PartType.Accessory:
                // #96: no score; the text or the movement lines.
                var accessoryText = WodText(fields.Description, hasLines, errors);
                return errors.Count > 0 ? (null, errors) : (new AccessoryPart(accessoryText), errors);

            case PartType.Rest:
                // #747: a duration and nothing else.
                return RestDuration(fields.Rest) is > 0 and var rest ? (new RestPart(rest), errors) : (null, [SessionError.PartRestInvalid]);

            default:
                var text = Description(fields.Description, errors);
                return errors.Count > 0 ? (null, errors) : (new FreeFormPart(text!), errors);
        }
    }

    /// <summary>
    /// AMRAP (#31): the duration, the workout, then the score: complete rounds and the reps of the last round. When a
    /// line counts something (<see cref="LineCount"/>), the last round is entered movement by movement (#521): each
    /// tile from 0 to its line's count, blank as 0, and the extra reps are their sum; "Tour complet" ignores the tiles,
    /// stores no last round and makes the extra reps 0. A part without such a line, or a post from a page before the
    /// tiles (no <see cref="PartFields.FullRound"/>, ADR 0025), keeps the extra reps typed; so does a part whose last round
    /// is one total (<see cref="PartFields.TotalRound"/>, ADR 0053), which is less than a round. The part of a plan
    /// (<paramref name="unscored"/>) has no score (ADR 0049).
    /// </summary>
    private static (SessionPart? Part, List<FormError> Errors) Amrap(PartFields fields, bool hasLines, bool unscored)
    {
        var errors = new List<SessionError>();
        var duration = Duration(fields.DurationMinutes, fields.DurationSeconds, required: true, SessionError.DurationRequired, SessionError.DurationInvalid, SessionError.DurationOutOfRange, MaxDurationSeconds, errors);
        var description = WodText(fields.Description, hasLines, errors);
        if (unscored)
        {
            return errors.Count > 0
                ? (null, [.. errors.Select(e => new FormError(null, e))])
                : (new AmrapPart(description, duration!.Value, null, null), []);
        }

        var lines = fields.Movements ?? [];
        var (setRounds, counts) = RoundCounts(lines);
        var rounds = setRounds ?? Count(fields.Rounds, SessionError.RoundsInvalid, errors);
        var formErrors = errors.Select(e => new FormError(null, e)).ToList();
        errors.Clear();

        int? extraReps;
        int[]? lastRound = null;
        if (fields.FullRound is null || counts.All(c => c == 0))
        {
            extraReps = Count(fields.ExtraReps, SessionError.ExtraRepsInvalid, errors);
            // ADR 0053: without a complete round, the total is the score itself, a number of reps of any size.
            if (fields.TotalRound && rounds > 0 && counts.Sum(c => (long)c) is > 0 and var round && extraReps >= round)
            {
                errors.Add(SessionError.LastRoundOverRound);
            }
        }
        else if (fields.FullRound == true)
        {
            extraReps = 0;
        }
        else
        {
            lastRound = new int[lines.Count];
            for (var l = 0; l < lines.Count; l++)
            {
                if (counts[l] == 0)
                {
                    continue;
                }

                if (!Whole(lines[l].LastRound?.Trim() ?? "", out var done))
                {
                    formErrors.Add(new(null, SessionError.LastRoundInvalid, Line: l));
                }
                else if (done > counts[l])
                {
                    formErrors.Add(new(null, SessionError.LastRoundOverCount, Line: l));
                }
                else
                {
                    lastRound[l] = done;
                }
            }

            extraReps = lastRound.Sum();
            if (extraReps > MaxCount)
            {
                errors.Add(SessionError.ExtraRepsInvalid);
            }
        }

        if (rounds == 0 && extraReps == 0 && formErrors.All(e => e.Line is null))
        {
            errors.Add(SessionError.ScoreRequired);
        }

        formErrors.AddRange(errors.Select(e => new FormError(null, e)));
        return formErrors.Count > 0
            ? (null, formErrors)
            : (new AmrapPart(description, duration!.Value, rounds, extraReps, lastRound), formErrors);
    }

    /// <summary>
    /// What a movement line counts in one round (#520, #521): the sum of its sets under <see cref="PartMovement.Count"/>,
    /// not times the part's count; 0 for a rest line. A value that is not valid counts nothing: its own error is what to
    /// fix. It is the most an AMRAP tile takes.
    /// </summary>
    public static int LineCount(LineFields line)
    {
        return (int)Math.Min(SetCounts(line).Sum(c => (long)c), int.MaxValue);
    }

    /// <summary>What each set of a line counts (#684), in order, leaving out the sets that count nothing; none for a rest line, nor for a buy-in, which is not in the rounds (#750).</summary>
    public static IReadOnlyList<int> SetCounts(LineFields line) => line.IsRest || line.BuyIn
        ? []
        : [.. ((LineSetFields[])[new(line.Reps, line.Quantities), .. line.MoreSets ?? []])
            .Select(set => PartMovement.Count(SetReps(set), SetQuantities(set))).Where(c => c > 0)];

    /// <summary><see cref="RoundCounts(IReadOnlyList{IReadOnlyList{int}})"/> for the lines of a form.</summary>
    public static (int? Rounds, int[] Counts) RoundCounts(IReadOnlyList<LineFields> lines) => RoundCounts([.. lines.Select(SetCounts)]);

    /// <summary>
    /// The rounds an AMRAP's lines make and what each line counts in a round (#684). One set of each movement is one
    /// round: when every line that counts something has at least two sets, the rounds are the fewest sets among them
    /// and a line counts its last set in a round; otherwise the rounds are typed (null here) and a line counts the sum
    /// of its sets (#521). <paramref name="sets"/> holds, per line, what each of its sets counts (see <see cref="SetCounts"/>).
    /// </summary>
    public static (int? Rounds, int[] Counts) RoundCounts(IReadOnlyList<IReadOnlyList<int>> sets)
    {
        var counting = sets.Where(s => s.Count > 0).ToList();
        return counting.Count > 0 && counting.All(s => s.Count >= 2)
            ? (counting.Min(s => s.Count), [.. sets.Select(s => s.Count > 0 ? s[^1] : 0)])
            : (null, [.. sets.Select(s => (int)Math.Min(s.Sum(c => (long)c), int.MaxValue))]);
    }

    /// <summary>The unit a line is counted in (#521), that of its first set; null when it counts reps.</summary>
    public static QuantityUnit? LineUnit(LineFields line) => PartMovement.CountedUnit(SetQuantities(new(line.Reps, line.Quantities)));

    /// <summary>
    /// Extra reps spread over the tiles of a last round in line order, each up to its line's count (#521): what a photo
    /// read (#428), or a part saved before the tiles. Null when they do not fit in one round.
    /// </summary>
    public static int[]? Spread(int extraReps, IReadOnlyList<int> counts)
    {
        if (extraReps < 0 || extraReps > counts.Sum(c => (long)c))
        {
            return null;
        }

        var left = extraReps;
        var tiles = new int[counts.Count];
        for (var l = 0; l < counts.Count; l++)
        {
            tiles[l] = Math.Min(left, counts[l]);
            left -= tiles[l];
        }

        return tiles;
    }

    private static int? SetReps(LineSetFields set)
    {
        var repsText = set.Reps?.Trim() ?? "";
        return repsText.Length > 0 && Whole(repsText, out var r) && r is >= 1 and <= PartMovement.MaxReps ? r : null;
    }

    private static IEnumerable<(QuantityUnit Unit, decimal Value)> SetQuantities(LineSetFields set) => (set.Quantities ?? [])
        .Select(q => (Unit: Quantity.FromCode(q.Unit), Text: q.Value?.Trim() ?? ""))
        .Where(q => q.Unit is not null && q.Text.Length > 0)
        .Select(q => (Unit: q.Unit!.Value, Parsed: Quantity.Parse(q.Text, q.Unit!.Value)))
        .Where(q => q.Parsed.Problem is null)
        .Select(q => (q.Unit, q.Parsed.Value));

    /// <summary>
    /// For Time (#32): an optional cap, the workout, then the outcome. Only the fields of the chosen outcome are
    /// read: a time typed and then "capped" chosen is ignored. The part of a plan (<paramref name="unscored"/>) has no
    /// outcome yet (ADR 0049).
    /// </summary>
    private static (SessionPart? Part, List<SessionError> Errors) ForTime(PartFields fields, bool hasLines, bool unscored, List<SessionError> errors)
    {
        var cap = Duration(fields.CapMinutes, fields.CapSeconds, required: false, SessionError.CapInvalid, SessionError.CapInvalid, SessionError.CapOutOfRange, MaxDurationSeconds, errors);
        var capValid = !errors.Contains(SessionError.CapInvalid) && !errors.Contains(SessionError.CapOutOfRange);
        var description = WodText(fields.Description, hasLines, errors);
        if (unscored)
        {
            return errors.Count > 0 ? (null, errors) : (ForTimePart.Unscored(description, cap), errors);
        }

        switch (fields.Outcome)
        {
            case ForTimeOutcome.Finished:
                var time = Duration(fields.TimeMinutes, fields.TimeSeconds, required: true, SessionError.TimeRequired, SessionError.TimeInvalid, SessionError.TimeOutOfRange, MaxTimeSeconds, errors);
                if (time > cap)
                {
                    errors.Add(SessionError.TimeOverCap);
                }

                return errors.Count > 0 ? (null, errors) : (ForTimePart.Finished(description, cap, time!.Value), errors);

            case ForTimeOutcome.Capped:
                if (cap is null && capValid)
                {
                    errors.Add(SessionError.CappedWithoutCap);
                }

                if (string.IsNullOrWhiteSpace(fields.RepsMissing) && !string.IsNullOrWhiteSpace(fields.RepsAtCap))
                {
                    var done = Count(fields.RepsAtCap, SessionError.RepsAtCapInvalid, errors);
                    return errors.Count > 0 ? (null, errors) : (ForTimePart.CappedWithRepsDone(description, cap!.Value, done!.Value), errors);
                }

                var missing = Bounded(fields.RepsMissing, 1, MaxCount, SessionError.RepsMissingRequired, SessionError.RepsMissingInvalid, errors);
                return errors.Count > 0 ? (null, errors) : (ForTimePart.Capped(description, cap!.Value, missing!.Value), errors);

            default:
                errors.Add(SessionError.OutcomeRequired);
                return (null, errors);
        }
    }

    /// <summary>
    /// EMOM (#33): the interval length (10 to 600 s) and count (1 to 120), the workout, then the result (#520), a
    /// number of reps from 1 to 99 999. Blank, it is the sum of the sets (a post without the script, an old outbox
    /// entry, ADR 0025), required when that is 0. "Tous tenus / Échec" and the intervals held, still posted by an old
    /// page, are ignored. The part of a plan (<paramref name="unscored"/>) has no result yet (ADR 0049).
    /// </summary>
    private static (SessionPart? Part, List<SessionError> Errors) Emom(PartFields fields, bool hasLines, bool unscored, List<SessionError> errors)
    {
        var length = Bounded(fields.IntervalSeconds, 10, 600, SessionError.IntervalLengthRequired, SessionError.IntervalLengthInvalid, errors);
        var count = Bounded(fields.IntervalCount, 1, 120, SessionError.IntervalCountRequired, SessionError.IntervalCountInvalid, errors);
        var description = WodText(fields.Description, hasLines, errors);
        if (unscored)
        {
            return errors.Count > 0 ? (null, errors) : (new EmomPart(description, length!.Value, count!.Value, null), errors);
        }


        int? total;
        if (string.IsNullOrWhiteSpace(fields.TotalReps))
        {
            // #601: the lines of a benchmark describe one interval, so their sum is not the result.
            total = string.IsNullOrWhiteSpace(fields.BenchmarkKey) ? SumOfSets(fields) : 0;
            if (total is 0)
            {
                errors.Add(SessionError.ResultRequired);
            }
            else if (total > MaxCount)
            {
                errors.Add(SessionError.TotalRepsInvalid);
            }
        }
        else
        {
            total = Bounded(fields.TotalReps, 1, MaxCount, SessionError.TotalRepsInvalid, SessionError.TotalRepsInvalid, errors);
        }

        return errors.Count > 0 ? (null, errors) : (new EmomPart(description, length!.Value, count!.Value, total!.Value), errors);
    }

    /// <summary>
    /// The sum of the sets of a part's movement lines as typed (#520), each counted under <see cref="PartMovement.Count"/>,
    /// multiplied by the times the part was done (#101). A value that is not valid counts nothing, an invalid count of
    /// times counts once: their own errors are what to fix. It pre-fills the EMOM result and is said in its note.
    /// </summary>
    public static int SumOfSets(PartFields fields)
    {
        var times = Whole(fields.Times?.Trim() ?? "", out var t) && t is >= 1 and <= SessionPart.MaxTimes ? t : 1;
        var sum = (fields.Movements ?? []).Sum(line => (long)LineCount(line));
        return (int)Math.Min(sum * times, int.MaxValue);
    }

    /// <summary>A required whole number from <paramref name="min"/> to <paramref name="max"/>.</summary>
    private static int? Bounded(string? text, int min, int max, SessionError missing, SessionError invalid, List<SessionError> errors)
    {
        var trimmed = text?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            errors.Add(missing);
            return null;
        }

        if (!Whole(trimmed, out var value) || value < min || value > max)
        {
            errors.Add(invalid);
            return null;
        }

        return value;
    }

    /// <summary>
    /// The text of an AMRAP, For Time or EMOM part (#91): optional when the part has movement lines, else required
    /// with its own message. Up to 2000 characters.
    /// </summary>
    private static string? WodText(string? text, bool hasLines, List<SessionError> errors)
    {
        var description = Clean(text);
        if (description is null && !hasLines)
        {
            errors.Add(SessionError.DescriptionOrMovementsRequired);
        }
        else if (description?.Length > SessionPart.DescriptionMaxLength)
        {
            errors.Add(SessionError.DescriptionTooLong);
            return null;
        }

        return description;
    }

    /// <summary>The workout text, 1 to 2000 characters. Returns null with an error added otherwise.</summary>
    private static string? Description(string? text, List<SessionError> errors)
    {
        var description = Clean(text);
        if (description is null)
        {
            errors.Add(SessionError.DescriptionRequired);
        }
        else if (description.Length > SessionPart.DescriptionMaxLength)
        {
            errors.Add(SessionError.DescriptionTooLong);
            return null;
        }

        return description;
    }

    /// <summary>
    /// A duration typed as whole minutes and seconds (0 to 59). A blank part counts as 0; both blank is "no
    /// duration", an error only when <paramref name="required"/>. Returns the seconds, or null with an error added.
    /// </summary>
    private static int? Duration(string? minutes, string? seconds, bool required, SessionError missing, SessionError invalid, SessionError outOfRange, int max, List<SessionError> errors)
    {
        var minutesText = minutes?.Trim() ?? "";
        var secondsText = seconds?.Trim() ?? "";
        if (minutesText.Length == 0 && secondsText.Length == 0)
        {
            if (required)
            {
                errors.Add(missing);
            }

            return null;
        }

        if (!Whole(minutesText, out var m) || !Whole(secondsText, out var s) || s > 59)
        {
            errors.Add(invalid);
            return null;
        }

        var total = (m * 60) + s;
        if (total < 1 || total > max)
        {
            errors.Add(outOfRange);
            return null;
        }

        return total;
    }

    /// <summary>A whole count, 0 or more; blank is 0. Returns null with <paramref name="invalid"/> added otherwise.</summary>
    private static int? Count(string? text, SessionError invalid, List<SessionError> errors)
    {
        if (Whole(text?.Trim() ?? "", out var value))
        {
            return value;
        }

        errors.Add(invalid);
        return null;
    }

    /// <summary>Digits only, at most <see cref="MaxCount"/>; blank is 0.</summary>
    private static bool Whole(string text, out int value)
    {
        if (text.Length == 0)
        {
            value = 0;
            return true;
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= MaxCount;
    }

    /// <summary>Line breaks as LF, surrounding blank space removed, and null for a blank value.</summary>
    /// <summary>
    /// The text a part was read from, with the line breaks a browser sends as CRLF kept as LF; null when blank or longer
    /// than the column holds, which leaves the part manual.
    /// </summary>
    private static string? SourceText(string? text)
    {
        var read = text?.Replace("\r\n", "\n", StringComparison.Ordinal);
        return string.IsNullOrWhiteSpace(read) || read.Length > SessionPart.DescriptionMaxLength ? null : read;
    }

    private static string? Clean(string? text)
    {
        var cleaned = text?.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();
        return string.IsNullOrEmpty(cleaned) ? null : cleaned;
    }
}
