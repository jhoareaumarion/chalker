using System.Globalization;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The next load of a movement from the plans done: <see cref="LoadProgression.Next"/>.</summary>
internal sealed class LoadProgressions : Subject
{
    private const string Row = "Pendlay row";
    private const string Carry = "Farmer carry";

    private static readonly DateTime At = new(2026, 12, 14, 18, 0, 0);

    /// <summary>A movement with a barbell, a dumbbell, a kettlebell, or none of them.</summary>
    private static readonly (string Name, StandardKind? Bell, bool Barbell)[] Kinds =
        [("a barbell", null, true), ("a dumbbell", StandardKind.Dumbbell, false), ("a kettlebell", StandardKind.Kettlebell, false), ("another load", null, false)];

    protected override IEnumerable<Case> Cases()
    {
        // Every load, up and down: on each side of a bell, of the empty bar and of the limits.
        foreach (var (name, bell, barbell) in Kinds)
        {
            foreach (var reps in new[] { 11, 15 })
            {
                foreach (var load in new[] { 1m, 2.5m, 3.75m, 4m, 5m, 8m, 10m, 11m, 12.5m, 15m, 20m, 22.5m, 24.99m, 25m, 32m, 50m, 60m, 200m, 495m, 497.5m, 499m, 500m })
                {
                    yield return Of(string.Create(CultureInfo.InvariantCulture, $"{load} kg with {name}, {reps} reps of 12 to 15"), [Done(load, [reps, 15, 15])], bell, barbell);
                }
            }
        }

        // The reps done against the target of each prescription, and what the reps planned say it was.
        foreach (var (name, prescription) in new[] { ("base", Prescription.Base), ("strength", Prescription.Strength), ("power", Prescription.Power), ("a lift", Prescription.Lift) })
        {
            foreach (var planned in new[] { 3, 6, 7, 12 })
            {
                foreach (var reps in new[] { 1, 2, 3, 5, 6, 11, 12, 14, 15, 20 })
                {
                    yield return Of($"{reps} reps of {planned} planned, proposed in {name}", [Done(60, [reps, reps, reps], planned)], proposed: prescription);
                }
            }
        }

        yield return Of("One set under the top", [Done(60, [15, 14, 15])]);
        yield return Of("One set under the bottom", [Done(60, [15, 15, 11])]);
        yield return Of("A set skipped, the others at the top", [Done(60, [15, 15, null])]);
        yield return Of("A set skipped, another short", [Done(60, [11, 15, null])]);
        yield return Of("The heaviest of the loads lifted", [Done(60, [15, 15, 15], loads: [55, 65, 60])]);
        yield return Of("A pair of bells", [Done(20, [15, 15, 15], pair: true)], StandardKind.Dumbbell, false);
        yield return Of("No session", []);
        yield return Of("No session with the movement", [Done(90, [15], movement: "Bench press")]);
        yield return Of("The most recent that has the movement", [Done(90, [15], movement: "Bench press"), Done(40, [12, 12, 12]), Done(60, [12, 12, 12])]);
        yield return Of("The most recent, of another prescription", [Done(70, [6, 6, 6], 5), Done(40, [15, 15, 15])]);
        yield return Of("The most recent, before one of another prescription", [Done(40, [15, 15, 15]), Done(70, [6, 6, 6], 5)]);
        yield return Of("Without a load, then a session before", [Done(0, [15, 15, 15]), Done(40, [15, 15, 15])]);
        yield return Of("A load of 0, then a session before", [Changed(Done(60, [15, 15, 15]), s => s.Parts[0].Movements.ForEach(m => Set(m.Quantities[0], nameof(LineQuantity.Value), 0m))), Done(40, [15, 15, 15])]);
        yield return Of("Not done, then a session before", [Session([Part("12", 60), Part("12", 60, "Bench press")], [null, null, null, 12, 12, 12]), Done(40, [15, 15, 15])]);

        // The sets that do not count.
        yield return Of("A warm-up part, heavier", [Session([Part("12", 90) with { Warmup = true }, Part("12", 60)], [15, 15, 15, 15, 15, 15])]);
        yield return Of("In a warm-up part only", [Session([Part("12", 90) with { Warmup = true }], [15, 15, 15])]);
        yield return Of("Warm-up sets of a line, heavier and short", [Session([Sets((90, true), (60, false), (60, false))], [5, 15, 15])]);
        yield return Of("The Force part of the lift, heavier", [Session([MadeUp.Force("Bench press", ("3", "90")), Part("5", 70, "Bench press")], [3, 6, 6, 6])], movement: "Bench press", proposed: Prescription.Strength);
        yield return Of("In a Force part only", [Session([MadeUp.Force("Bench press", ("3", "90"))], [3])], movement: "Bench press", proposed: Prescription.Strength);
        yield return Of("Two parts with the movement, one in reps of strength", [Session([Part("12", 60), Part("5", 70)], [15, 15, 15, 15, 15, 15])]);

        // Holds: 30 to 45 s.
        foreach (var seconds in new int?[][] { [45, 45, 45], [45, 40, 45], [45, 29, 45], [30, 30, 30], [44, 45, 45], [60, 50, 45], [45, 45, null], [29, 45, null], [null, null, null] })
        {
            var name = string.Join(", ", seconds.Select(s => s?.ToString(CultureInfo.InvariantCulture) ?? "not timed"));
            yield return Of($"Held {name}", [Held(40, seconds)], movement: Carry);
            yield return Of($"Held {name}, a pair of kettlebells", [Held(24, seconds, pair: true)], StandardKind.Kettlebell, false, movement: Carry);
        }

        yield return Of("A hold proposed in strength too", [Held(40, [45, 45, 45])], movement: Carry, proposed: Prescription.Strength);
        yield return Of("Reps then a hold of the same movement: the reps count", [Changed(Done(60, [15, 15, 15]), s => Set(s.PlannedSets[0], nameof(PlannedSet.Reps), null))]);
        yield return Of("Neither reps nor a time planned", [Changed(Done(60, [15, 15, 15]), s => s.PlannedSets.ForEach(p => Set(p, nameof(PlannedSet.Reps), null))), Done(40, [15, 15, 15])]);
        yield return Of("Reps done that nobody noted", [Changed(Done(60, [15, 15, 15]), s => Set(s.Parts[0].Movements[0], nameof(PartMovement.Reps), null))]);
    }

    private static Case Of(string name, Session[] sessions, StandardKind? bell = null, bool barbell = true, string movement = Row, Prescription? proposed = null)
    {
        var (movementId, prescription) = (MadeUp.Movement(movement).Id, proposed ?? Prescription.Base);
        return new(name, new { sessions, movementId, bell, barbell, proposed = prescription }, () =>
            LoadProgression.Next(sessions, movementId, bell, barbell, prescription) is var (loadKg, pair) ? new { loadKg, pair } : null);
    }

    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static PartFields Part(string reps, decimal load, string movement = Row, bool pair = false) =>
        MadeUp.Renfo("3", new LineFields(MadeUp.Movement(movement).Id, reps, load == 0 ? [] : [new("kg", Number(load), pair)]));

    /// <summary>One line, set by set.</summary>
    private static PartFields Sets(params (decimal Load, bool Warmup)[] sets)
    {
        LineSetFields[] all = [.. sets.Select(s => new LineSetFields("12", [new("kg", Number(s.Load))], s.Warmup))];
        return MadeUp.Renfo("1", new LineFields(MadeUp.Movement(Row).Id, "12", all[0].Quantities, MoreSets: all[1..], Warmup: all[0].Warmup));
    }

    /// <summary>A plan done with the reps of each step, null for one not done, at the load planned or at these.</summary>
    private static Session Session(PartFields[] parts, int?[] reps, decimal[]? loads = null)
    {
        var plan = MadeUp.Plan(At, parts);
        var results = SessionRun.Steps(plan).Select((step, i) => (step, i)).Where(s => reps[s.i] is not null)
            .ToDictionary(s => s.i, s => new RunResult(reps[s.i], loads?[s.i] ?? s.step.LoadKg));
        return Finished(plan, results);
    }

    private static Session Done(decimal load, int?[] reps, int planned = 12, bool pair = false, string movement = Row, decimal[]? loads = null) =>
        Session([Part(Number(planned), load, movement, pair)], [.. reps, null, null], loads);

    private static Session Held(decimal load, int?[] seconds, bool pair = false) =>
        Finished(MadeUp.Plan(At, Part(null!, load, Carry, pair)), seconds.Select((s, i) => (s, i)).ToDictionary(s => s.i, s => new RunResult(null, load, s.s)));

    private static Session Finished(Session plan, Dictionary<int, RunResult> results) =>
        SessionRun.Finish(plan, results, At, MadeUp.Created) ? plan : throw new InvalidOperationException("Nothing was done.");

    private static Session Changed(Session session, Action<Session> change)
    {
        change(session);
        return session;
    }

    private static void Set(object entity, string property, object? value) => SessionTextData.Set(entity, property, value);
}
