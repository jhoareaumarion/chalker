using System.Xml.Linq;
using Chalker.Domain;
using Chalker.Web.Pages.Prs;
using Chalker.Web.Pages.Sessions;
using Chalker.Web.Resources;
using static Chalker.Comparison.MadeUp;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The sets of an attempt, drawn over time (<see cref="PrChart"/>) and as tiles (<see cref="PrPlanModel.Tiles(PrAttempt, string, decimal?, EffortOf, Microsoft.Extensions.Localization.IStringLocalizer{Prs})"/>).
/// The texts are their keys; the description in words is left out.
/// </summary>
internal sealed class PrCharts : Subject
{
    private static readonly DateOnly Today = new(2026, 12, 14);

    private static readonly List<Movement> Lifts = [.. AllMovements.Where(m => m.IsLift)];

    protected override IEnumerable<Case> Cases()
    {
        foreach (var (lift, reps, records) in new (string, int, RepMaxRecord[])[]
        {
            ("Back squat", 1, [Of("Back squat", 1, 105)]), ("Back squat", 3, [Of("Back squat", 1, 105), Of("Back squat", 3, 97.5m)]), ("Back squat", 5, [Of("Back squat", 5, 90)]),
            ("Deadlift", 1, [Of("Deadlift", 1, 245)]), ("Deadlift", 5, [Of("Deadlift", 1, 480)]), ("Snatch", 1, [Of("Snatch", 1, 62.5m)]), ("Strict press", 1, [Of("Strict press", 1, 15)]),
            ("Clean", 1, [Of("Back squat", 1, 105)]), ("Bench press", 5, [Of("Bench press", 1, 82.25m)]), ("Strict press", 3, [Of("Bench press", 1, 30)]),
            ("Sots press", 3, []), ("Back squat", 5, []), ("Hang power snatch", 1, []), ("Hang power snatch", 1, [Of("Snatch", 1, 80)]),
        })
        {
            var attempt = Domain.PrAttempts.For(Lift(lift), Seed(lift), reps, Lifts, records, Movements, Today);
            var from = records.Length == 0 ? "nothing" : string.Join(", ", records.Select(r => FormattableString.Invariant($"{Lifts.Single(l => l.Id == r.MovementId).Name} {r.Reps} x {r.LoadKg} kg")));
            yield return Case($"{lift} at {reps} from {from}", attempt, attempt.Max?.LoadKg, EffortOf.Max);
            foreach (var (name, sets) in new (string, (int, decimal, bool)[])[]
            {
                ("one set", [(reps, 60, false)]), ("two sets", [(5, 40, true), (reps, 60.25m, false)]), ("warm-up only", [(5, 20, true), (3, 40, true)]),
                ("a long ramp", [(10, 20, true), (8, 40, true), (5, 60, true), (3, 80, true), (reps, 90, false), (reps, 100, false), (reps, 110, false), (reps, 120, false), (reps, 125, false)]),
            })
            {
                yield return Case($"{lift} at {reps} from {from}, {name}", Domain.PrAttempts.With(attempt, Seed(lift), sets, flagged: true), attempt.Max?.LoadKg, EffortOf.Max);
            }
        }

        // The Force part of a Renfo: no target, and a line that is a record, an estimate or a base.
        PrSet[] force = [new(5, 52.5m, PrSetKind.Warmup, 90), new(3, 72.5m, PrSetKind.Warmup, 90), new(3, 90, PrSetKind.Attempt, 180), new(3, 90, PrSetKind.Attempt, 0)];
        foreach (var (basis, effort) in new[] { (PrBasis.Record, EffortOf.Max), (PrBasis.Estimate, EffortOf.Estimate), (PrBasis.Start, EffortOf.Start) })
        {
            yield return Case($"A Renfo from {basis}", new PrAttempt(basis, 3, false, force, 105, null, null, null, null), 105, effort);
        }

        // On each side of what changes the lines of the loads and of the minutes, and rests of every form.
        foreach (var high in new[] { 80m, 85, 85.5m, 90, 95, 190, 195, 200, 205, 210 })
        {
            yield return Case(FormattableString.Invariant($"From 5 to {high} kg"), Sets((1, 5, 60), (1, high, 0)), null, EffortOf.Max);
        }

        foreach (var rest in new[] { 0, 30, 45, 59, 60, 89, 90, 389, 390, 391, 570, 600 })
        {
            yield return Case($"A rest of {rest} s", Sets((1, 60, rest), (1, 70, 0)), 100, EffortOf.Max);
        }

        yield return Case("A single set, a line at the top", new PrAttempt(PrBasis.Record, 1, false, [new(1, 2.5m, PrSetKind.Target, 0)], 499, 2.5m, null, null, null), 499, EffortOf.Max);
        yield return Case("A record with a set after its target", new PrAttempt(PrBasis.Record, 1, false, [new(1, 100, PrSetKind.Target, 180), new(1, 105, PrSetKind.Extra, 0)], 97.5m, 100, null, null, null), 100, EffortOf.Max);
        yield return Case("A first PR of a single set", new PrAttempt(PrBasis.FirstPr, 3, false, [new(3, 30, PrSetKind.Attempt, 0)], null, null, null, null, null), null, EffortOf.Max);
        yield return Case("A set without a load", Sets((1, 0, 60), (1, 60, 0)), 100, EffortOf.Max);
    }

    private static PrAttempt Sets(params (int Reps, decimal Kg, int Pause)[] sets) =>
        new(PrBasis.Record, 1, false, [.. sets.Select(s => new PrSet(s.Reps, s.Kg, PrSetKind.Attempt, s.Pause))], null, null, null, null, null);

    private static Case Case(string name, PrAttempt attempt, decimal? maxKg, EffortOf basis) => new(name, new { attempt, maxKg, basis }, () =>
    {
        var texts = new Keys<Prs>();
        return new
        {
            chart = Drawing.Of(PrChart.Render(attempt, "Lift", texts)).Skip(1),
            legend = XDocument.Parse(PrChart.Legend(attempt, texts).ToString()!).Root!.Elements("li").Select(li => li.Value),
            tiles = PrPlanModel.Tiles(attempt, "Lift", maxKg, basis, texts),
        };
    });

    private static RepMaxRecord Of(string lift, int reps, decimal kg) => Record(Lift(lift), reps, kg, new(2026, 12, 1));

    private static SeedMovement Seed(string name) => Movements.Find(Domain.Movement.KeyOf(name))!;
}
