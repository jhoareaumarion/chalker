using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Pages.Sessions;
using static Chalker.Comparison.MadeUp;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// « Enregistrer » on a new session: what the page of the site does with its forms, in its order, up to the session and
/// the records it adds, then the PRs to attempt that the board shows after it. Left out: the movements the catalogue lacks, which the page adds in its database.
/// </summary>
internal sealed class NewSessions : Subject
{
    /// <summary>The time it is on the phone.</summary>
    private static readonly DateTime Now = new(2026, 12, 14, 19, 0, 0);

    private static readonly DateTimeOffset Instant = new(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);

    private static readonly MovementChoices Choices = new(AllMovements, Movements);

    private static readonly HashSet<Guid> Lifts = [.. AllMovements.Where(m => m.IsLift).Select(m => m.Id)];

    protected override IEnumerable<Case> Cases()
    {
        RepMaxRecord[] records =
        [
            Record(Lift("Back squat"), 5, 90, new(2026, 11, 1)),
            Record(Lift("Back squat"), 3, 105, new(2026, 11, 1)),
            Record(Lift("Deadlift"), 5, 200, new(2026, 11, 1)),
        ];
        foreach (var (name, session) in Sessions().Concat(SessionForms.MoreSessions()))
        {
            var parts = session.Parts.OrderBy(p => p.Position).ToList();
            yield return Of($"Done: {name}", Now.AddHours(-1), 7, () => [.. parts.Select(PartForm.From)], records);
            yield return Of($"To come: {name}", Now.AddDays(1), 7, () => [.. parts.Select(PartForm.From)], records);
        }

        PartForm Squat(string? load) => new() { Type = "strength", Lifts = [Lift("Back squat").Id.ToString()], ForceCapMin = "20", Sets = [new() { Reps = "3", Load = load }] };
        foreach (var load in new[] { "107,5", "107.5", "105", "105,01", "1050", "107,555", "", "abc" })
        {
            yield return Of($"A load typed {load}|", Now, null, () => [Squat(load)], records);
        }

        foreach (var value in new[] { "52,5", "52.5", "52,555", "0", "", null })
        {
            yield return Of($"A quantity typed {value ?? "null"}|", Now, null, () => [Amrap("4", Line("Thruster", "10", new() { Unit = "kg", Value = value }))]);
        }

        foreach (var c in Force(records).Concat(Renfo(records)))
        {
            yield return c;
        }

        yield return Of("The quantity a line lacks is the choice of the athlete", Now, null, () => [Amrap("4", Line("Box jump", "10"), Line("KB swing", "10"), Line("Pull-up", "10"), Line("Row erg", "10"))]);
        yield return Of("A line without a movement of the catalogue", Now, null, () => [Amrap("4", (Guid.Empty.ToString(), "10", null), Line("Pull-up", "10"))]);
        yield return Of("Notes", Now, 10, () => [Amrap("4", Line("Pull-up", "10"))], notes: "  Bonnes sensations\n");
        yield return Of("Notes too long", Now, null, () => [Amrap("4", Line("Pull-up", "10"))], notes: new string('a', 2001));
        yield return Of("In a minute", Now.AddMinutes(1), 5, () => [Amrap(null, Line("Pull-up", "10"))]);
        yield return Of("In a minute, with a score", Now.AddMinutes(1), 5, () => [Amrap("4", Line("Pull-up", "10"))]);
        yield return Of("Without a score", Now, null, () => [Amrap(null, Line("Pull-up", "10"))]);
        yield return Of("No part", Now, null, () => []);
        yield return Of("A rest alone", Now, null, () => [new() { Type = "rest", Rest = "2:00" }]);
        yield return Of("Eleven parts", Now, null, () => [.. Enumerable.Range(0, 11).Select(_ => Amrap("4", Line("Pull-up", "10")))]);
        yield return Of("Two parts, each with its error", Now, null, () => [Amrap("x", Line("Pull-up", "0")), new() { Type = "free_form", Description = " " }]);
    }

    private static IEnumerable<Case> Force(RepMaxRecord[] records)
    {
        static SetForm Set(int lift, string? reps, string? load, string? percent = null, bool warmup = false, bool failed = false) => new() { Lift = lift, Reps = reps, Load = load, Percent = percent, Warmup = warmup, Failed = failed };
        static PartForm Of(string? cap, string[] lifts, params SetForm[] sets) => new() { Type = "strength", ForceCapMin = cap, Lifts = [.. lifts.Select(l => l.Length == 0 ? "" : Lift(l).Id.ToString())], Sets = [.. sets] };
        Case One(string name, params PartForm[] parts) => NewSessions.Of($"Force: {name}", Now, 8, () => [.. parts], records);
        string[] squat = ["Back squat"];

        yield return One("two lifts, with their % and a first record", Of("15", ["Back squat", "Push press"], Set(0, "2", "115", "95"), Set(0, "3", "107,5", "90"), Set(0, "3", "107,5", "90"), Set(1, "5", "40,5"), Set(1, "5", "40.5")));
        yield return One("a warm-up and a failure are no record", Of("15", squat, Set(0, "1", "60", warmup: true), Set(0, "3", "150", "100", warmup: true), Set(0, "3", "110", "90"), Set(0, "1", "140", "105", failed: true)));
        yield return One("a failure alone", Of("15", squat, Set(0, "1", "140", failed: true)));
        yield return One("the weight of the body", Of("15", squat, Set(0, "5", "0"), Set(0, "5", "0", "50")));
        yield return One("a PR to attempt, without a record", Of("15", squat, Set(0, "8", "95", "75"), Set(0, "10", "90")));
        yield return One("the same lift in two parts", Of("15", squat, Set(0, "5", "95")), Of("10", squat, Set(0, "5", "100"), Set(0, "1", "120")));
        yield return One("a lift without a set", Of("15", ["Back squat", "Deadlift"], Set(0, "5", "95")));
        yield return One("no lift", Of("15", [""], Set(0, "5", "95")));
        yield return One("no set", Of("15", squat));
        foreach (var cap in new[] { null, "0", "1", "120", "121", "x" })
        {
            yield return One($"a time of {cap ?? "null"}", Of(cap, squat, Set(0, "5", "80")));
        }

        foreach (var reps in new[] { "", "0", "1", "100", "101", "2,5" })
        {
            yield return One($"{reps}| reps", Of("15", squat, Set(0, "5", "80"), Set(0, reps, "80")));
        }

        foreach (var percent in new[] { "", "0", "1", "150", "151", "72,5" })
        {
            yield return One($"{percent}| %", Of("15", squat, Set(0, "5", "80", percent)));
        }

        foreach (var load in new[] { "0", "500", "500,5", "52,5", "52.5", "-5" })
        {
            yield return One($"a load of {load}|", Of("15", squat, Set(0, "5", load)));
        }

        foreach (var count in new[] { 20, 21 })
        {
            yield return One($"{count} sets", Of("15", squat, [.. Enumerable.Range(0, count).Select(_ => Set(0, "5", "80"))]));
        }
    }

    private static IEnumerable<Case> Renfo(RepMaxRecord[] records)
    {
        static QuantityForm Kg(string value, bool pair = false, string? seconds = null) => new() { Unit = "kg", Value = value, Pair = pair, ExtraUnit = seconds is null ? null : "s", ExtraValue = seconds };
        static QuantityForm Seconds(string value) => new() { Unit = "s", Value = value };
        // As the steps give it: the first set of each line, then the others.
        static PartForm Of(string?[] rounds, params (string Movement, int Block, (string? Reps, QuantityForm? Quantity)[] Sets)[] lines)
        {
            var part = new PartForm
            {
                Type = "accessory",
                BlockRounds = [.. rounds],
                BlockOf = [.. lines.Select(l => l.Block)],
                Movements = [.. lines.Select(l => Movement(l.Movement).Id.ToString())],
                Reps = [.. lines.Select(l => l.Sets[0].Reps)],
            };
            foreach (var (i, line) in lines.Index())
            {
                foreach (var (at, (reps, quantity)) in line.Sets.Index())
                {
                    if (at == 0 && quantity is not null)
                    {
                        quantity.Line = i;
                        part.Qty.Add(quantity);
                    }
                    else if (at > 0)
                    {
                        part.MoreSets.Add(new() { Line = i, Reps = reps, Unit = quantity?.Unit, Value = quantity?.Value, Pair = quantity?.Pair ?? false, ExtraUnit = quantity?.ExtraUnit, ExtraValue = quantity?.ExtraValue });
                    }
                }
            }

            return part;
        }

        Case One(string name, Func<PartForm> part) => NewSessions.Of($"Renfo: {name}", Now, 8, () => [part()], records);

        yield return One("sets that differ, the heaviest of each count of reps a record", () => Of(["1"], ("Back squat", 0, [("5", Kg("90")), ("5", Kg("92,5")), ("3", Kg("105")), ("1", Kg("110")), ("8", Kg("100"))])));
        yield return One("by sets, a rest after each", () => Of(["1"], ("DB Row", 0, [("12", Kg("17,5", pair: true)), ("10", Kg("20", pair: true))]), ("Rest", 0, [("1:30", null), ("1:30", null)]), ("Plank", 0, [(null, Kg("10", seconds: "45")), (null, Seconds("60"))])));
        yield return One("by rounds, in reps and in time", () => Of(["4"], ("DB Row", 0, [("12", Kg("22,5"))]), ("Plank", 0, [(null, Seconds("45"))]), ("Rest", 0, [("1:00", null)])));
        yield return One("in two blocks, a lift among them", () => Of(["3", "2"], ("Back squat", 0, [("5", Kg("95"))]), ("Push-up", 0, [("10", null)]), ("Row erg", 1, [(null, Seconds("60"))])));
        yield return One("a lift with a load in each hand is no record", () => Of(["1"], ("Back squat", 0, [("5", Kg("100", pair: true))])));
        yield return One("a lift held for a time is no record", () => Of(["1"], ("Back squat", 0, [(null, Kg("150", seconds: "30"))])));
        yield return One("a lift without a load, and one of 0 kg", () => Of(["1"], ("Back squat", 0, [("5", null)]), ("Deadlift", 0, [("5", Kg("0"))])));
        yield return One("rests alone", () => Of(["1"], ("Rest", 0, [("1:00", null)])));
        foreach (var rounds in new[] { "", "0", "10", "11", "99", "100", "x" })
        {
            yield return One($"{rounds}| rounds", () => Of([rounds], ("Push-up", 0, [("10", null)])));
            yield return One($"{rounds}| rounds of the second block", () => Of(["2", rounds], ("Push-up", 0, [("10", null)]), ("Plank", 1, [(null, Seconds("45"))])));
        }

        foreach (var load in new[] { "52,5", "52.5", "500", "500,5", "17,555" })
        {
            yield return One($"a second set of {load}|", () => Of(["1"], ("Back squat", 0, [("5", Kg("50")), ("5", Kg(load))])));
        }

        foreach (var reps in new[] { "", "0", "999", "1000" })
        {
            yield return One($"a second set of {reps}| reps", () => Of(["1"], ("Push-up", 0, [("10", null), (reps, null)])));
        }

        foreach (var rest in new[] { "0:04", "0:05", "30:00", "30:01" })
        {
            yield return One($"a rest of {rest}", () => Of(["1"], ("Push-up", 0, [("10", null)]), ("Rest", 0, [(rest, null)])));
        }

        foreach (var count in new[] { 20, 21 })
        {
            yield return One($"{count} sets", () => Of(["1"], ("Push-up", 0, [.. Enumerable.Repeat<(string?, QuantityForm?)>(("10", null), count)])));
        }

        foreach (var count in new[] { 15, 16 })
        {
            yield return One($"{count} movements", () => Of(["1"], [.. Enumerable.Repeat<(string, int, (string?, QuantityForm?)[])>(("Push-up", 0, [("10", null)]), count)]));
        }
    }

    private static (string, string?, QuantityForm?) Line(string movement, string? reps, QuantityForm? quantity = null) => (Movement(movement).Id.ToString(), reps, quantity);

    private static PartForm Amrap(string? rounds, params (string Movement, string? Reps, QuantityForm? Quantity)[] lines)
    {
        var part = new PartForm
        {
            Type = "amrap",
            DurationMin = "12",
            Rounds = rounds,
            ExtraReps = null,
            Movements = [.. lines.Select(l => l.Movement)],
            Reps = [.. lines.Select(l => l.Reps)],
        };
        foreach (var (i, line) in lines.Index())
        {
            if (line.Quantity is { } quantity)
            {
                quantity.Line = i;
                part.Qty.Add(quantity);
            }
        }

        return part;
    }

    private static Case Of(string name, DateTime performed, int? rpe, Func<List<PartForm>> parts, RepMaxRecord[]? records = null, string? notes = null)
    {
        records ??= [];
        var athlete = Athlete.FirstSignIn("https://login.example", "made-up", "Made up", Created);
        athlete.ChooseDefaults(50, 15, 16);
        var input = new
        {
            performed = performed.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture),
            notes,
            rpe,
            parts = parts().Select(SessionForms.Shown),
            records,
            defaults = new { athlete.DefaultBoxCm, athlete.DefaultDumbbellKg, athlete.DefaultKettlebellKg },
            now = Instant,
            localNow = Now.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
        };
        return new(name, input, () =>
        {
            var forms = parts();
            foreach (var form in forms)
            {
                form.ShareUnits();
                form.OneQuantityPerLine(Choices, athlete.DefaultFor);
            }

            var (value, errors) = SessionInput.Validate(performed, notes, [.. forms.Select(f => f.ToFields(Choices))], Now, planned: false, canPlan: true, Benchmarks);
            if (value is null)
            {
                return new { recorded = (object?)null, errors, toAttempt = (object?)null };
            }

            var session = Domain.Session.Create(value with { Rpe = rpe }, Instant);
            var (removed, added) = Domain.AutomaticPrs.Apply(session, records, Instant, Lifts);
            RepMaxRecord[] held = [.. records.Except(removed), .. added];
            var recorded = held.Select(r => r.MovementId).ToHashSet();
            var dropped = AllMovements.Where(m => m.IsLift && recorded.Contains(m.Id)).ToDictionary(m => m.Id, m => Movements.Find(m.NameKey)?.Drop ?? false);
            var toAttempt = Domain.PrsToAttempt.Of([session], held, dropped, DateOnly.FromDateTime(Now)).Select(l => new { l.LiftId, l.Attempts });
            return new { recorded = new { movements = Array.Empty<Movement>(), session, removed, added }, errors, toAttempt };
        });
    }
}
