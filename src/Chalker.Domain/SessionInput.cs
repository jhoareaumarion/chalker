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
    RepsAtCapRequired,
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
    PlanScoredType,
}

/// <summary>
/// An error of the session form: of the session itself when <see cref="Part"/> is null, else of that part, and of
/// one of its Strength sets when <see cref="Set"/> is set, or of one of its movement lines when <see cref="Line"/> is
/// (all 0-based). With <see cref="Line"/>, <see cref="Set"/> names a set of the line after its first (#138).
/// </summary>
public sealed record FormError(int? Part, SessionError Code, int? Set = null, int? Line = null, int? Quantity = null, int? Lift = null);

/// <summary>
/// One movement line as typed (#91, #92): a catalogue movement, its reps and its quantities. On a rest line (#95)
/// <see cref="Reps"/> holds the duration, "1:00" or "1", and quantities are ignored. <see cref="Reps"/> and
/// <see cref="Quantities"/> are those of the first set; <see cref="MoreSets"/> are the following ones (#138).
/// </summary>
public sealed record LineFields(Guid MovementId, string? Reps = null, IReadOnlyList<QuantityFields>? Quantities = null, bool IsRest = false, IReadOnlyList<LineSetFields>? MoreSets = null, bool Warmup = false);

/// <summary>One further set of a movement line as typed (#138).</summary>
public sealed record LineSetFields(string? Reps = null, IReadOnlyList<QuantityFields>? Quantities = null, bool Warmup = false);

/// <summary>One quantity of a movement line as typed (#92): a unit code, a value, and the pair toggle (#93), kept on kg only.</summary>
/// <remarks>
/// <see cref="Allowed"/> is the closed list of values for a standard quantity (#97): the standard values, plus a value
/// the line already had when it was saved; null when the value is typed.
/// </remarks>
public sealed record QuantityFields(string? Unit, string? Value, bool Pair = false, IReadOnlyList<decimal>? Allowed = null);

/// <summary>One Strength set as typed (#43), with the 0-based index of its lift among the part's lifts (#103).</summary>
public sealed record SetFields(string? Reps, string? Load, int Lift = 0, bool Warmup = false);

/// <summary>
/// One part of the session form, with every value as typed. Only the fields of <see cref="Type"/> are read; a part
/// with no type is refused (#78). <see cref="SourceText"/> is the text of the whiteboard block the part was read from
/// (#462), for a part still of the type it was read as; null for any other part.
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
    bool? HeldAll = null, // Accepted and ignored since #520 (ADR 0025), as IntervalsCompleted; removed with #523.
    string? IntervalsCompleted = null,
    string? Load = null, // Accepted and ignored since #522 (ADR 0025: a queued post stays readable); removed with #523.
    IReadOnlyList<Guid?>? Lifts = null,
    IReadOnlyList<SetFields>? Sets = null,
    string? Note = null,
    IReadOnlyList<LineFields>? Movements = null,
    string? Times = null,
    bool Warmup = false,
    string? SourceText = null,
    string? TotalReps = null);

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

    /// <summary>The types that have a score, which a plan cannot have.</summary>
    private static bool Scored(PartType? type) => type is PartType.Amrap or PartType.ForTime or PartType.Emom;

    /// <summary>
    /// Checks the date and time (not after <paramref name="now"/>, ADR 0018), the notes (up to 2000 characters)
    /// and every part under the rules of its type. Line breaks arrive as CRLF from a browser and are kept as LF, so
    /// one line break counts as one character. Blank optional fields become null.
    /// A plan (#204, ADR 0029) is dated the day of <paramref name="now"/> or later instead, at any time, and has no
    /// part with a score: no AMRAP, For Time or EMOM. With <paramref name="canPlan"/>, a date and time after
    /// <paramref name="now"/> make a plan instead of being refused, unless a part has a score (#257).
    /// </summary>
    public static (Valid? Value, IReadOnlyList<FormError> Errors) Validate(DateTime? performed, string? notes, IReadOnlyList<PartFields> parts, DateTime now, bool planned = false, bool canPlan = false)
    {
        var errors = new List<FormError>();
        planned |= canPlan && performed > now && !parts.Any(p => Scored(p.Type));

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

        var validParts = new List<SessionPart>();
        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i].Type is null)
            {
                errors.Add(new(i, SessionError.TypeRequired));
                continue;
            }

            // A score is a result, which a plan has not yet.
            if (planned && Scored(parts[i].Type))
            {
                errors.Add(new(i, SessionError.PlanScoredType));
                continue;
            }

            var wod = parts[i].Type is PartType.Amrap or PartType.ForTime or PartType.Emom or PartType.Accessory;
            var lines = wod ? parts[i].Movements ?? [] : [];
            // Rest lines alone do not describe a WOD (#95).
            var (part, partErrors) = parts[i].Type == PartType.Strength ? Strength(parts[i]) : Wrap(ValidatePart(parts[i], lines.Any(l => !l.IsRest)));
            if (wod)
            {
                // #60, #91: up to 15 lines, the same movement allowed on several; the caller passes only ids it
                // found in the catalogue. Reps are optional, 1 to 999.
                if (lines.Count > PartMovement.MaxPerPart)
                {
                    partErrors.Add(new(null, SessionError.MovementCountInvalid));
                }

                var valid = new List<(Guid, IReadOnlyList<(int?, IReadOnlyList<(QuantityUnit, decimal, bool)>, bool)>, int?)>();
                for (var l = 0; l < lines.Count; l++)
                {
                    if (lines[l].IsRest)
                    {
                        var rest = RestDuration(lines[l].Reps);
                        if (rest is 0)
                        {
                            partErrors.Add(new(null, SessionError.RestDurationInvalid, Line: l));
                        }

                        valid.Add((lines[l].MovementId, [(null, [], false)], rest is > 0 ? rest : null));
                        continue;
                    }

                    LineSetFields[] sets = [new(lines[l].Reps, lines[l].Quantities, lines[l].Warmup), .. lines[l].MoreSets ?? []];
                    if (sets.Length > PartMovement.MaxSets)
                    {
                        partErrors.Add(new(null, SessionError.MovementSetCountInvalid, Line: l));
                    }

                    valid.Add((lines[l].MovementId, [.. sets.Select((set, s) => LineSet(set, l, s, partErrors))], null));
                }

                if (partErrors.Count > 0)
                {
                    part = null;
                }
                else
                {
                    part?.ListMovements(valid);
                }
            }

            // #101: every type but Free-form is done 1 to 10 times; blank is once. Its error comes first, as its field.
            if (parts[i].Type is not PartType.FreeForm)
            {
                var timesText = parts[i].Times?.Trim() ?? "";
                if (timesText.Length == 0)
                {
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

            // ADR 0020: any type but Free-form keeps the flag; only Strength and Renfo act on it (ADR 0028).
            if (parts[i].Warmup && parts[i].Type is not PartType.FreeForm)
            {
                part?.MarkWarmup();
            }

            // #462, ADR 0041: a part read from a photo keeps the block's text as read, whatever was edited since.
            if (SourceText(parts[i].SourceText) is { } read)
            {
                part?.ReadFromImage(read);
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

    /// <summary>
    /// The length of a rest line (#95), typed "m:ss" or as whole minutes: null when blank, 0 when invalid or outside
    /// 0:05 to 30:00, else the seconds.
    /// </summary>
    private static int? RestDuration(string? text)
    {
        var trimmed = text?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            return null;
        }

        var parts = trimmed.Split(':');
        var ok = parts.Length switch
        {
            1 => Whole(parts[0], out var m) && parts[0].Length > 0 ? m * 60 : -1,
            2 => Whole(parts[0], out var mm) && parts[1].Length == 2 && Whole(parts[1], out var ss) && ss < 60 ? (mm * 60) + ss : -1,
            _ => -1,
        };
        return ok is >= PartMovement.MinRestSeconds and <= PartMovement.MaxRestSeconds ? ok : 0;
    }

    /// <summary>
    /// Set <paramref name="set"/> of line <paramref name="line"/> (#138): optional reps, 1 to 999, and its quantities.
    /// Errors of the sets after the first carry their index.
    /// </summary>
    private static (int?, IReadOnlyList<(QuantityUnit, decimal, bool)>, bool) LineSet(LineSetFields fields, int line, int set, List<FormError> errors)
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
        return (reps, quantities, fields.Warmup);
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
        for (var i = 0; i < sets.Count; i++)
        {
            var repsText = sets[i].Reps?.Trim() ?? "";
            var repsOk = repsText.Length > 0 && Whole(repsText, out var reps) && reps is >= 1 and <= StrengthSet.MaxReps;
            if (!repsOk)
            {
                errors.Add(new(null, SessionError.SetRepsInvalid, i));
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
            if (repsOk && loadError is null && lift is { } id)
            {
                if (sets[i].Warmup)
                {
                    warmups.Add(valid.Count);
                }

                valid.Add((id, int.Parse(repsText, CultureInfo.InvariantCulture), load));
            }
        }

        var note = Clean(fields.Note);
        if (note?.Length > StrengthPart.NoteMaxLength)
        {
            errors.Add(new(null, SessionError.NoteTooLong));
        }

        return errors.Count > 0 ? (null, errors) : (new StrengthPart(valid, cap!.Value, note, warmups), errors);
    }

    /// <summary>
    /// Checks one part; the errors come in the order of the fields on the form. A WOD part with movement lines
    /// (<paramref name="hasLines"/>) does not need its text (#91).
    /// </summary>
    private static (SessionPart? Part, List<SessionError> Errors) ValidatePart(PartFields fields, bool hasLines)
    {
        var errors = new List<SessionError>();
        switch (fields.Type)
        {
            case PartType.Amrap:
                var duration = Duration(fields.DurationMinutes, fields.DurationSeconds, required: true, SessionError.DurationRequired, SessionError.DurationInvalid, SessionError.DurationOutOfRange, MaxDurationSeconds, errors);
                var description = WodText(fields.Description, hasLines, errors);
                var rounds = Count(fields.Rounds, SessionError.RoundsInvalid, errors);
                var extraReps = Count(fields.ExtraReps, SessionError.ExtraRepsInvalid, errors);
                if (rounds == 0 && extraReps == 0)
                {
                    errors.Add(SessionError.ScoreRequired);
                }

                return errors.Count > 0 ? (null, errors) : (new AmrapPart(description, duration!.Value, rounds!.Value, extraReps!.Value), errors);

            case PartType.ForTime:
                return ForTime(fields, hasLines, errors);

            case PartType.Emom:
                return Emom(fields, hasLines, errors);

            case PartType.Accessory:
                // #96: no score; the text or the movement lines.
                var accessoryText = WodText(fields.Description, hasLines, errors);
                return errors.Count > 0 ? (null, errors) : (new AccessoryPart(accessoryText), errors);

            default:
                var text = Description(fields.Description, errors);
                return errors.Count > 0 ? (null, errors) : (new FreeFormPart(text!), errors);
        }
    }

    /// <summary>
    /// For Time (#32): an optional cap, the workout, then the outcome. Only the fields of the chosen outcome are
    /// read: a time typed and then "capped" chosen is ignored.
    /// </summary>
    private static (SessionPart? Part, List<SessionError> Errors) ForTime(PartFields fields, bool hasLines, List<SessionError> errors)
    {
        var cap = Duration(fields.CapMinutes, fields.CapSeconds, required: false, SessionError.CapInvalid, SessionError.CapInvalid, SessionError.CapOutOfRange, MaxDurationSeconds, errors);
        var capValid = !errors.Contains(SessionError.CapInvalid) && !errors.Contains(SessionError.CapOutOfRange);
        var description = WodText(fields.Description, hasLines, errors);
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

                int? reps = null;
                if (string.IsNullOrWhiteSpace(fields.RepsAtCap))
                {
                    errors.Add(SessionError.RepsAtCapRequired);
                }
                else
                {
                    reps = Count(fields.RepsAtCap, SessionError.RepsAtCapInvalid, errors);
                }

                return errors.Count > 0 ? (null, errors) : (ForTimePart.Capped(description, cap!.Value, reps!.Value), errors);

            default:
                errors.Add(SessionError.OutcomeRequired);
                return (null, errors);
        }
    }

    /// <summary>
    /// EMOM (#33): the interval length (10 to 600 s) and count (1 to 120), the workout, then the result (#520), a
    /// number of reps from 1 to 99 999. Blank, it is the sum of the sets (a post without the script, an old outbox
    /// entry, ADR 0025), required when that is 0. "Tous tenus / Échec" and the intervals held, still posted by an old
    /// page, are ignored.
    /// </summary>
    private static (SessionPart? Part, List<SessionError> Errors) Emom(PartFields fields, bool hasLines, List<SessionError> errors)
    {
        var length = Bounded(fields.IntervalSeconds, 10, 600, SessionError.IntervalLengthRequired, SessionError.IntervalLengthInvalid, errors);
        var count = Bounded(fields.IntervalCount, 1, 120, SessionError.IntervalCountRequired, SessionError.IntervalCountInvalid, errors);
        var description = WodText(fields.Description, hasLines, errors);

        int? total;
        if (string.IsNullOrWhiteSpace(fields.TotalReps))
        {
            total = SumOfSets(fields);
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
        var sum = 0L;
        foreach (var line in (fields.Movements ?? []).Where(l => !l.IsRest))
        {
            foreach (var set in (LineSetFields[])[new(line.Reps, line.Quantities), .. line.MoreSets ?? []])
            {
                var repsText = set.Reps?.Trim() ?? "";
                int? reps = repsText.Length > 0 && Whole(repsText, out var r) && r is >= 1 and <= PartMovement.MaxReps ? r : null;
                var quantities = (set.Quantities ?? [])
                    .Select(q => (Unit: Quantity.FromCode(q.Unit), Text: q.Value?.Trim() ?? ""))
                    .Where(q => q.Unit is not null && q.Text.Length > 0)
                    .Select(q => (Unit: q.Unit!.Value, Parsed: Quantity.Parse(q.Text, q.Unit!.Value)))
                    .Where(q => q.Parsed.Problem is null)
                    .Select(q => (q.Unit, q.Parsed.Value));
                sum += PartMovement.Count(reps, quantities);
            }
        }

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
