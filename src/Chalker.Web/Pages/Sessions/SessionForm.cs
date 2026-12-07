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
    ];

    /// <summary>The name a type goes by in the classes that show its fields (<c>t-amrap</c>, <c>if-amrap</c>, #78).</summary>
    public static string ClassOf(PartType type) => type switch
    {
        PartType.Amrap => "amrap",
        PartType.ForTime => "fortime",
        PartType.Emom => "emom",
        PartType.Strength => "strength",
        PartType.Accessory => "accessory",
        _ => "free",
    };

    /// <summary>The type chosen, as its form value; a new part has none (#78).</summary>
    public string? Type { get; set; }

    public string? Description { get; set; }

    /// <summary>How many times the part was done (#101), as typed; 1 for a new part.</summary>
    public string? Times { get; set; } = "1";

    /// <summary>The count typed, when it is a whole number from 1 to 10.</summary>
    public int? TimesValue => int.TryParse(Times, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var t) && t is >= 1 and <= SessionPart.MaxTimes ? t : null;

    /// <summary>The AMRAP duration in whole minutes (#121), as typed.</summary>
    public string? DurationMin { get; set; }

    public string? Rounds { get; set; } = "0";

    public string? ExtraReps { get; set; } = "0";

    public string? CapMin { get; set; }

    /// <summary><c>finished</c> or <c>capped</c>; a new For Time part starts as finished.</summary>
    public string? Outcome { get; set; } = "finished";

    public string? TimeMin { get; set; }

    public string? TimeSec { get; set; }

    public string? RepsAtCap { get; set; }

    /// <summary>The length of an EMOM interval in seconds; 60 by default (#33).</summary>
    public string? IntervalSeconds { get; set; } = "60";

    public string? IntervalCount { get; set; }

    /// <summary><c>all</c> or <c>failed</c>; nothing is chosen for a new EMOM part.</summary>
    public string? Result { get; set; }

    public string? IntervalsCompleted { get; set; }

    public string? Load { get; set; }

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

    /// <summary>The reps of each movement line, as typed, at the same index as <see cref="Movements"/> (#91).</summary>
    public List<string?> Reps { get; set; } = [];

    /// <summary>The quantity of every line (#92, #120), each with the 0-based index of its line; one per line once filled.</summary>
    public List<QuantityForm> Qty { get; set; } = [];

    /// <summary>The quantities of line <paramref name="line"/>, in order.</summary>
    public List<QuantityForm> QuantitiesOf(int line) => [.. Qty.Where(q => q.Line == line)];

    /// <summary>The reps typed on line <paramref name="index"/>, or null.</summary>
    public string? RepsAt(int index) => index < Reps.Count ? Reps[index] : null;

    /// <summary>The reps a new movement line starts with (#120).</summary>
    public const string DefaultReps = "10";

    /// <summary>The value a new cal quantity starts with (#120).</summary>
    public const string DefaultCalories = "10";

    /// <summary>
    /// Gives every movement line exactly one quantity (#120): a line saved with several keeps its first (#92); a line
    /// without one gets the movement's default unit, or none, with its default value: the athlete's for a standard
    /// quantity, 10 for cal, else empty. A rest line has no quantity and a line that takes no reps has no reps.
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
            }

            if (movement.IsRest)
            {
                continue;
            }

            if (Qty.FirstOrDefault(q => q.Line == line) is { } first)
            {
                filled.Add(first);
                continue;
            }

            var unit = movement.DefaultUnit;
            var value = unit == QuantityUnit.Cal ? DefaultCalories
                : Standards.For(movement.Implements, unit) is { } kind ? Number(defaultFor(kind))
                : null;
            filled.Add(new QuantityForm { Line = line, Unit = unit is { } u ? Quantity.Code(u) : null, Value = value });
        }

        Qty = filled;
    }

    /// <summary>Makes <see cref="Reps"/> as long as <see cref="Movements"/>, so that a line action moves both.</summary>
    public void AlignReps()
    {
        while (Reps.Count < Movements.Count)
        {
            Reps.Add(null);
        }

        if (Reps.Count > Movements.Count)
        {
            Reps.RemoveRange(Movements.Count, Reps.Count - Movements.Count);
        }
    }

    /// <summary>Whether the movement picker is open.</summary>
    public bool Picking { get; set; }

    /// <summary>The picker's search, as typed.</summary>
    public string? Query { get; set; }

    /// <summary>The movements ticked in the picker, not yet added.</summary>
    public List<string> Add { get; set; } = [];

    /// <summary>The name of a missing movement to add to the catalogue (#62), as typed.</summary>
    public string? NewName { get; set; }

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

    /// <summary>The EMOM total as m:ss when the length and count typed are valid, else null.</summary>
    public string? EmomTotal =>
        int.TryParse(IntervalSeconds, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var length) && length is >= 10 and <= 600
        && int.TryParse(IntervalCount, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var count) && count is >= 1 and <= 120
            ? PartText.Duration(length * count)
            : null;

    /// <summary>The largest number of intervals held on a failed EMOM, when the count typed is valid.</summary>
    public int? MaxCompleted =>
        int.TryParse(IntervalCount, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var count) && count is >= 1 and <= 120 ? count - 1 : null;

    /// <summary>The type chosen, or null when none is: a new part, or an unknown value (#78).</summary>
    public PartType? ChosenType => Types.FirstOrDefault(t => t.Value == Type) is { Value: not null } known ? known.Type : null;

    /// <summary>A saved part as the form shows it for editing (#34): every value as an athlete would type it.</summary>
    public static PartForm From(SessionPart part)
    {
        var form = new PartForm
        {
            Description = part.Description,
            Times = Text(part.Times),
            Movements = [.. part.Movements.OrderBy(m => m.Position).Select(m => m.MovementId.ToString())],
            Reps = [.. part.Movements.OrderBy(m => m.Position).Select(m => m.RestSeconds is { } rest ? PartText.Duration(rest) : m.Reps is { } r ? Text(r) : null)],
            Qty = [.. part.Movements.OrderBy(m => m.Position).SelectMany((m, line) => m.OrderedQuantities().Select(q => new QuantityForm { Line = line, Unit = Quantity.Code(q.Unit), Value = Number(q.Value), Pair = q.Pair, Original = Number(q.Value) }))],
        };
        switch (part)
        {
            case FreeFormPart:
                form.Type = "free_form";
                break;
            case AccessoryPart accessory:
                form.Type = "accessory";
                form.Load = accessory.LoadKg is { } accessoryLoad ? Kg(accessoryLoad) : null;
                break;
            case AmrapPart amrap:
                form.Type = "amrap";
                form.DurationMin = WholeMinutes(amrap.DurationSeconds);
                form.Rounds = Text(amrap.Rounds);
                form.ExtraReps = Text(amrap.ExtraReps);
                form.Load = amrap.LoadKg is { } amrapLoad ? Kg(amrapLoad) : null;
                break;
            case ForTimePart forTime:
                form.Type = "for_time";
                if (forTime.TimeCapSeconds is { } cap)
                {
                    form.CapMin = WholeMinutes(cap);
                }

                form.Outcome = forTime.Outcome == ForTimeOutcome.Finished ? "finished" : "capped";
                if (forTime.TimeSeconds is { } time)
                {
                    (form.TimeMin, form.TimeSec) = MinutesSeconds(time);
                }

                form.RepsAtCap = forTime.RepsAtCap is { } reps ? Text(reps) : null;
                form.Load = forTime.LoadKg is { } forTimeLoad ? Kg(forTimeLoad) : null;
                break;
            case EmomPart emom:
                form.Type = "emom";
                form.IntervalSeconds = Text(emom.IntervalSeconds);
                form.IntervalCount = Text(emom.IntervalCount);
                form.Result = emom.HeldAll ? "all" : "failed";
                form.IntervalsCompleted = emom.HeldAll ? null : Text(emom.IntervalsCompleted);
                form.Load = emom.LoadKg is { } load ? Kg(load) : null;
                break;
            case StrengthPart strength:
                form.Type = "strength";
                var lifts = strength.LiftIds();
                form.Lifts = [.. lifts.Select(id => (string?)id.ToString())];
                form.Sets = [.. lifts.SelectMany((id, l) => strength.SetsOf(id).Select(s => new SetForm { Lift = l, Reps = Text(s.Reps), Load = Kg(s.LoadKg) }))];
                if (strength.CapSeconds is { } forceCap)
                {
                    form.ForceCapMin = WholeMinutes(forceCap);
                }

                form.Note = strength.Note;
                break;
        }

        return form;
    }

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
        Result switch { "all" => true, "failed" => false, _ => null },
        IntervalsCompleted,
        Load,
        [.. LiftList().Select(id => choices.Find(id) is { IsLift: true } lift ? (Guid?)lift.Id : null)],
        [.. Sets.Select(s => new SetFields(s.Reps, s.Load, s.Lift))],
        Note,
        Times: Times,
        Movements: [.. Movements.Select((id, i) => (Choice: choices.Find(id), Reps: RepsAt(i), Index: i)).Where(l => l.Choice is not null)
            .Select(l => new LineFields(
                l.Choice!.Id,
                l.Choice.TakesReps || l.Choice.IsRest ? l.Reps : null,
                // #120: one quantity per line, and an empty value means no quantity, whatever the unit.
                [.. QuantitiesOf(l.Index).Take(1).Where(q => !string.IsNullOrWhiteSpace(q.Value)).Select(q => new QuantityFields(q.Unit, q.Value, q.Pair && l.Choice.IsBell, Allowed(l.Choice, q)))],
                l.Choice.IsRest))]);
}

/// <summary>Why a missing movement was not added (#62).</summary>
public enum NewMovementError
{
    NameLength,
    Duplicate,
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
}

/// <summary>One Strength set of the form, as typed.</summary>
public sealed class SetForm
{
    /// <summary>The 0-based index of the set's lift among the part's lifts (#103).</summary>
    public int Lift { get; set; }

    public string? Reps { get; set; }

    public string? Load { get; set; }
}

/// <summary>
/// What the session form needs to show one part: its values, its 0-based index, the number of parts, its errors
/// (with <see cref="FormError.Part"/> already matched) and the movement catalogue.
/// </summary>
public sealed record PartFormView(PartForm Part, int Index, int Count, IReadOnlyList<FormError> Errors, MovementChoices Choices, Func<StandardKind, decimal>? Defaults = null)
{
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
        _ when error.Lift is { } lift => lift == 0 ? "lift" : $"lift{lift + 1}",
        ({ } set, _) => $"s{set + 1}-{(error.Code == SessionError.SetRepsInvalid ? "reps" : "load")}",
        (_, { } line) when error.Quantity is { } q => $"mv{line + 1}-q{q + 1}-{(error.Code is SessionError.QuantityUnitRequired or SessionError.QuantityUnitRepeated ? "unit" : "value")}",
        (_, { } line) => $"mv{line + 1}-reps",
        _ => FieldOf(error.Code),
    };

    private static string FieldOf(SessionError error) => error switch
    {
        SessionError.DurationRequired or SessionError.DurationInvalid or SessionError.DurationOutOfRange => "dur-min",
        SessionError.RoundsInvalid or SessionError.ScoreRequired => "rounds",
        SessionError.ExtraRepsInvalid => "reps",
        SessionError.CapInvalid or SessionError.CapOutOfRange or SessionError.CappedWithoutCap => "cap-min",
        SessionError.CapRequired or SessionError.ForceCapInvalid or SessionError.ForceCapOutOfRange => "fcap-min",
        SessionError.OutcomeRequired => "out-finished",
        SessionError.TimeRequired or SessionError.TimeInvalid or SessionError.TimeOutOfRange or SessionError.TimeOverCap => "time-min",
        SessionError.RepsAtCapRequired or SessionError.RepsAtCapInvalid => "capreps",
        SessionError.IntervalLengthRequired or SessionError.IntervalLengthInvalid => "len",
        SessionError.IntervalCountRequired or SessionError.IntervalCountInvalid => "count",
        SessionError.ResultRequired => "res-all",
        SessionError.IntervalsCompletedRequired or SessionError.IntervalsCompletedInvalid => "done",
        SessionError.LoadNotANumber or SessionError.LoadTooPrecise or SessionError.LoadOutOfRange => "load",
        SessionError.TypeRequired => "t-amrap",
        SessionError.TimesInvalid => "times",
        SessionError.LiftRequired => "lift",
        SessionError.SetCountInvalid => "addset",
        SessionError.NoteTooLong => "note",
        SessionError.MovementCountInvalid => "mv",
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
/// The structural buttons of the session form (#38, #43), each a round trip that returns the same form: <c>add</c>
/// adds a part with no type at the end (#78), <c>up-2</c> and <c>down-2</c> move part 2, <c>remove-2</c> removes it,
/// <c>addset-2</c> adds a set to part 2 and
/// <c>rmset-2-3</c> removes its set 3. Numbers are 1-based, as on screen. An action that cannot apply (moving the
/// first part up, removing the only part or set, an eleventh part, a twenty-first set) does nothing.
/// </summary>
public static class PartActions
{
    public static void Apply(List<PartForm> parts, string action)
    {
        var words = action.Split('-');
        if (words is ["add"])
        {
            if (parts.Count < SessionInput.MaxParts)
            {
                parts.Add(new PartForm());
            }

            return;
        }

        if (words is ["mv", var verb, var partNumber, .. var rest] && Number(partNumber, parts.Count) is { } partIndex)
        {
            Movements(parts[partIndex], verb, rest);
            return;
        }

        if (words.Length < 2 || Number(words[1], parts.Count) is not { } index)
        {
            return;
        }

        var part = parts[index];
        switch (words)
        {
            case ["up", _] when index > 0:
                (parts[index - 1], parts[index]) = (parts[index], parts[index - 1]);
                break;
            case ["down", _] when index < parts.Count - 1:
                (parts[index + 1], parts[index]) = (parts[index], parts[index + 1]);
                break;
            case ["remove", _] when parts.Count > 1:
                parts.RemoveAt(index);
                break;
            // #101: − and + on the count, from what was typed (1 when it is not a valid count).
            case ["less", _]:
                part.Times = Math.Max(1, (part.TimesValue ?? 2) - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                break;
            case ["more", _]:
                part.Times = Math.Min(SessionPart.MaxTimes, (part.TimesValue ?? 0) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                break;
            case ["addset", _, ..] when part.Sets.Count < StrengthPart.MaxSets:
                // "Add set" repeats the previous set of the same lift (#43, #103); without a lift number, the last lift.
                var lifts = part.LiftList();
                var liftIndex = words is [_, _, var liftText] && Number(liftText, lifts.Count) is { } l ? l : lifts.Count - 1;
                var last = part.Sets.LastOrDefault(s => s.Lift == liftIndex);
                part.Sets.Insert(part.Sets.FindLastIndex(s => s.Lift <= liftIndex) + 1, new SetForm { Lift = liftIndex, Reps = last?.Reps, Load = last?.Load });
                break;
            case ["addlift", _] when part.Sets.Count < StrengthPart.MaxSets:
                // #103: a new lift starts with one empty set.
                part.LiftList().Add(null);
                part.Sets.Add(new SetForm { Lift = part.Lifts.Count - 1 });
                break;
            case ["rmlift", _, var liftNumber] when part.LiftList().Count > 1 && Number(liftNumber, part.Lifts.Count) is { } removed:
                part.Lifts.RemoveAt(removed);
                part.Sets.RemoveAll(s => s.Lift == removed);
                part.Sets.ForEach(s => s.Lift -= s.Lift > removed ? 1 : 0);
                break;
            case ["rmset", _, var set] when Number(set, part.Sets.Count) is { } setIndex && part.Sets.Count(s => s.Lift == part.Sets[setIndex].Lift) > 1:
                part.Sets.RemoveAt(setIndex);
                break;
        }
    }

    /// <summary>
    /// The movement list and picker of a part (#60): <c>mv-open-2</c>, <c>mv-close-2</c>, <c>mv-search-2</c> and
    /// <c>mv-clear-2</c> drive the picker of part 2; <c>mv-add-2</c> appends the ticked movements, up to 15, and
    /// closes it; <c>mv-up-2-3</c>, <c>mv-down-2-3</c> and <c>mv-remove-2-3</c> act on its movement 3. A line's
    /// quantity is filled in by <see cref="PartForm.OneQuantityPerLine"/>, not by a button (#120).
    /// </summary>
    private static void Movements(PartForm part, string verb, string[] rest)
    {
        part.AlignReps();
        var list = part.Movements;
        var reps = part.Reps;
        var at = rest is [var m] ? Number(m, list.Count) : null;
        switch (verb, at)
        {
            case ("open", null) or ("search", null):
                part.Picking = true;
                break;
            case ("close", null):
                (part.Picking, part.Query) = (false, null);
                part.Add.Clear();
                break;
            case ("clear", null):
                part.Query = null;
                break;
            case ("add", null):
                // The same movement can be on several lines (#91): a ticked movement is added even when listed.
                foreach (var id in part.Add.Distinct())
                {
                    if (list.Count < PartMovement.MaxPerPart)
                    {
                        list.Add(id);
                        reps.Add(PartForm.DefaultReps);
                    }
                }

                (part.Picking, part.Query) = (false, null);
                part.Add.Clear();
                break;
            case ("up", { } i) when i > 0:
                (list[i - 1], list[i]) = (list[i], list[i - 1]);
                (reps[i - 1], reps[i]) = (reps[i], reps[i - 1]);
                SwapQuantities(part, i - 1, i);
                break;
            case ("down", { } i) when i < list.Count - 1:
                (list[i + 1], list[i]) = (list[i], list[i + 1]);
                (reps[i + 1], reps[i]) = (reps[i], reps[i + 1]);
                SwapQuantities(part, i, i + 1);
                break;
            case ("remove", { } i):
                list.RemoveAt(i);
                reps.RemoveAt(i);
                part.Qty.RemoveAll(q => q.Line == i);
                part.Qty.ForEach(q => q.Line -= q.Line > i ? 1 : 0);
                break;
        }
    }

    private static void SwapQuantities(PartForm part, int a, int b)
    {
        foreach (var quantity in part.Qty)
        {
            quantity.Line = quantity.Line == a ? b : quantity.Line == b ? a : quantity.Line;
        }

        part.Qty = [.. part.Qty.OrderBy(q => q.Line)];
    }

    /// <summary>A 1-based number from 1 to <paramref name="count"/>, as a 0-based index.</summary>
    private static int? Number(string text, int count) =>
        int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number) && number >= 1 && number <= count
            ? number - 1
            : null;
}
