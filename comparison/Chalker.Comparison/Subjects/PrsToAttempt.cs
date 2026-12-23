using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The PRs worth attempting (ADR 0060, ADR 0064): <see cref="Domain.PrsToAttempt"/>.</summary>
internal sealed class PrsToAttempt : Subject
{
    private static readonly DateTime Now = new(2026, 12, 21, 18, 30, 0);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now);
    private static readonly string[] Three = ["Back squat", "Deadlift", "Bench press"];

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("Nothing at all", [], []);
        yield return Of("The ready-made sessions", [.. MadeUp.Sessions().Select(s => s.Session)], [.. MadeUp.AllMovements.Where(m => m.IsLift).SelectMany(m => RepMaxRecord.RepChoices.Select(n => MadeUp.Record(m, n, 25, Today.AddDays(-300))))]);

        RepMaxRecord[] all = [.. Three.Append("Clean").SelectMany(l => RepMaxRecord.RepChoices.Select(n => Record(l, n, 20)))];
        foreach (var reps in new[] { "1", "2", "3", "4", "5", "6", "10", "11", "40" })
        {
            var squat = MadeUp.Line("Back squat", reps, ("kg", "100"));
            var clean = MadeUp.Line("Clean", reps, ("kg", "80"));
            yield return Of($"Each type of part, {reps} reps",
                [
                    MadeUp.Session(Now.AddDays(-5), MadeUp.Amrap("10", "5", "0", squat)), MadeUp.Session(Now.AddDays(-4), MadeUp.ForTime("10", "8:00", clean)),
                    MadeUp.Session(Now.AddDays(-3), MadeUp.Emom("60", "10", "50", MadeUp.Line("Deadlift", reps, ("kg", "120")))),
                    MadeUp.Session(Now.AddDays(-2), MadeUp.Renfo("1", MadeUp.Line("Bench press", reps, ("kg", "60"))), MadeUp.Force("Clean", (reps, "70"))),
                ], all);
        }

        // The estimate is worked out with a division before it is rounded down: every load of a bar, at 3, 5 and 10 reps.
        foreach (var reps in new[] { "3", "5", "7", "10" })
        {
            decimal[] loads = [.. Enumerable.Range(0, 73).Select(i => 20 + i * 2.5m), 41.3m, 101.25m, 133.33m];
            RepMaxRecord[] light = [Record("Back squat", 1, 1), Record("Back squat", 3, 1), Record("Back squat", 5, 1)];
            var lifts = new Dictionary<Guid, bool> { [MadeUp.Lift("Back squat").Id] = false };
            yield return new($"The estimates of a Force set of {reps} reps, at each load", new { reps = int.Parse(reps, System.Globalization.CultureInfo.InvariantCulture), loads, today = Today }, () => loads.Select(load =>
                Domain.PrsToAttempt.Of([MadeUp.Session(Now, MadeUp.Force("Back squat", (reps, load.ToString(System.Globalization.CultureInfo.InvariantCulture))))], light, lifts, Today).Single().Attempts.Select(a => a.EstimateKg)));
        }

        var set = MadeUp.Session(Now.AddDays(-1), MadeUp.Force("Back squat", ("5", "100")));
        yield return Of("An estimate of 115 kg, 2.5 kg above the PR", [set], [Record("Back squat", 1, 112.5m)]);
        yield return Of("An estimate of 115 kg, less than 2.5 kg above the PR", [set], [Record("Back squat", 1, 112.51m)]);
        yield return Of("The PR is the heaviest record, one after today included", [set], [Record("Back squat", 1, 90), Record("Back squat", 1, 114, -3)]);
        yield return Of("A rep count without a record", [set], [Record("Back squat", 3, 90), Record("Deadlift", 1, 90)]);
        yield return Of("Ignored at the same estimate", [set], [Record("Back squat", 1, 90), Record("Back squat", 3, 90)], [new(MadeUp.Lift("Back squat").Id, 1, 115, MadeUp.Created), new(MadeUp.Lift("Deadlift").Id, 3, 200, MadeUp.Created)]);
        yield return Of("Ignored at a lower estimate", [set], [Record("Back squat", 1, 90)], [new(MadeUp.Lift("Back squat").Id, 1, 114.99m, MadeUp.Created)]);

        foreach (var days in new[] { -1, 0, 84, 85 })
        {
            yield return Of($"A session of {days} days ago", [MadeUp.Session(Now.AddDays(-days), MadeUp.Force("Back squat", ("5", "100")))], all);
        }

        yield return Of("The last minute of the oldest day, and the first of the next one", [MadeUp.Session(new(2026, 9, 27, 23, 59, 0), MadeUp.Force("Back squat", ("5", "100"))), MadeUp.Session(new(2026, 9, 28, 0, 0, 0), MadeUp.Force("Deadlift", ("5", "100")))], all);
        yield return Of("A plan, a warm-up, a failed set, a pair of bells and a line without a load",
            [
                MadeUp.Plan(Now, MadeUp.Force("Back squat", ("5", "100"))),
                MadeUp.Session(Now, MadeUp.Force("Back squat") with { Sets = [new("5", "100", Warmup: true), new("5", "110", Failed: true)] },
                    MadeUp.Amrap("10", "5", "0", new LineFields(MadeUp.Lift("Deadlift").Id, "5", [new("kg", "32", Pair: true)]), MadeUp.Line("Bench press", "5"))),
            ], all);
        yield return Of("A Force set of a lift that was not asked for", [set], all, lifts: ["Deadlift"]);

        yield return Of("The highest estimate, whatever the date",
            [Squat(-10, "100"), Squat(-2, "90"), Squat(-20, "95")], all);
        yield return Of("The latest of equal estimates, by the day then by the hour",
            [Squat(-2, "100"), MadeUp.Session(Now.AddDays(-1), MadeUp.Amrap("10", "5", "0", MadeUp.Line("Back squat", "9", ("kg", "100.5")))), MadeUp.Session(Now.AddDays(-1).AddHours(-3), MadeUp.Renfo("1", MadeUp.Line("Back squat", "5", ("kg", "100")))), Squat(-3, "100")], all);
        yield return Of("The best rep count of a lift: the largest gain, then the lowest", [set], [Record("Back squat", 1, 110), Record("Back squat", 3, 95), Record("Back squat", 5, 95)]);
        yield return Of("The best of equal gains is of the newest set", [Squat(-5, "100"), MadeUp.Session(Now.AddDays(-1), MadeUp.Force("Back squat", ("3", "100")), MadeUp.Force("Back squat", ("1", "115")))], [Record("Back squat", 1, 57.5m), Record("Back squat", 3, 52.5m), Record("Back squat", 5, 50)]);
        yield return Of("The best of equal gains and dates is the lowest rep count", [set], [Record("Back squat", 5, 50), Record("Back squat", 3, 52.5m), Record("Back squat", 1, 57.5m)]);

        string[] five = [.. Three, "Strict press", "Front squat"];
        Session[] alike = [.. five.Select(l => MadeUp.Session(Now.AddDays(-1), MadeUp.Force(l, ("5", "100"))))];
        yield return Of("The largest gain first", alike, [Record("Back squat", 1, 100), Record("Deadlift", 1, 80), Record("Bench press", 1, 90), Record("Strict press", 1, 110), Record("Front squat", 1, 60)], lifts: five);
        yield return Of("Equal gains: the newest set first",
            [.. five.Select((l, i) => MadeUp.Session(Now.AddDays(-(i * 2 % 5)), MadeUp.Force(l, ("5", "100"))))], [.. five.Select(l => Record(l, 1, 100))], lifts: five);
        yield return Of("Equal gains and dates: the order of the ids", alike, [.. five.Select(l => Record(l, 1, 100))], lifts: five);
        yield return Of("Equal gains and dates, read the other way round", [.. alike.Reverse()], [.. five.Select(l => Record(l, 1, 100))], lifts: five);
    }

    private static Session Squat(int days, string load) => MadeUp.Session(Now.AddDays(days), MadeUp.Force("Back squat", ("5", load)));

    private static RepMaxRecord Record(string lift, int reps, decimal loadKg, int daysAgo = 200) => MadeUp.Record(MadeUp.Lift(lift), reps, loadKg, Today.AddDays(-daysAgo));

    private static Case Of(string name, Session[] sessions, RepMaxRecord[] records, PrAttemptDismissal[]? dismissed = null, string[]? lifts = null)
    {
        var asked = (lifts?.Select(MadeUp.Lift) ?? MadeUp.AllMovements.Where(m => m.IsLift)).ToDictionary(m => m.Id, m => MadeUp.Movements.Find(m.NameKey)!.Drop);
        return new(name, new { sessions, records, lifts = lifts is null ? null : asked, today = Today, dismissed = dismissed ?? [] }, () =>
            Domain.PrsToAttempt.Of(sessions, records, asked, Today, dismissed?.ToDictionary(d => (d.MovementId, (int)d.Reps), d => d.EstimateKg)).Select(l => new
            {
                l.LiftId,
                attempts = l.Attempts.Select(a => new { attempt = a, gain = a.Gain }),
                best = l.Best.Reps,
            }));
    }
}
