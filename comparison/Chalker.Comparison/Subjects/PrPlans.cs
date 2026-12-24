using System.Reflection;
using Chalker.Domain;
using Chalker.Web.Pages.Prs;
using Chalker.Web.Pages.Sessions;
using Chalker.Web.Resources;
using static Chalker.Comparison.MadeUp;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The parts of the plan of a PR session, and what the picker of a Renfo for a lift says of each: what these pages work out
/// without reading the database, which they do to check the choice.
/// </summary>
internal sealed class PrPlans : Subject
{
    private static readonly DateOnly Today = new(2026, 12, 14);

    private static readonly List<Movement> Lifts = [.. AllMovements.Where(m => m.IsLift)];

    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    protected override IEnumerable<Case> Cases()
    {
        var some = new[] { Of("Back squat", 1, 105), Of("Bench press", 3, 71.25m), Of("Snatch", 1, 60), Of("Deadlift", 5, 120) };
        foreach (var warmups in new[] { true, false })
        {
            var with = warmups ? "with warm-ups" : "without warm-ups";
            foreach (var reps in new[] { 1, 3, 5 })
            {
                yield return Parts($"Presses and squats at {reps}, {with}", some, warmups, ("Back squat", reps), ("Bench press", reps), ("Strict press", reps));
                yield return Parts($"Lifts without a record at {reps}, {with}", [], warmups, ("Deadlift", reps), ("Sots press", reps));
            }

            yield return Parts($"Lifts that are dropped, {with}", some, warmups, ("Clean", 1), ("Snatch", 1));
            yield return Parts($"Lifts that are dropped, without a record, {with}", [], warmups, ("Hang power snatch", 1), ("Snatch", 1));
        }

        foreach (var (name, records) in new (string, RepMaxRecord[])[]
        {
            ("no record", []),
            ("records at every rep count", [.. some, Of("Back squat", 3, 97.3m), Of("Bench press", 5, 66), Of("Front squat", 3, 81.12m), Of("Clean and jerk", 1, 70.25m)]),
            ("a record of the next day", [Record(Lift("Back squat"), 1, 120, Today.AddDays(1)), Of("Back squat", 5, 80)]),
            ("the bench press alone", [Of("Bench press", 5, 66.6m)]),
        })
        {
            foreach (var sex in new Sex?[] { null, Sex.Women, Sex.Men })
            {
                yield return new($"The tiles of the picker of a Renfo: {name}, {sex?.ToString() ?? "no sex"}", new { rule = "tiles", records, sex }, () => Tiles(records, sex));
            }
        }
    }

    private static RepMaxRecord Of(string lift, int reps, decimal kg) => Record(Lift(lift), reps, kg, new(2026, 12, 1));

    private static Case Parts(string name, RepMaxRecord[] records, bool warmups, params (string Lift, int Reps)[] picks) =>
        new(name, new { rule = "parts", records, warmups, picks = picks.Select(p => new { movementId = Lift(p.Lift).Id, p.Reps }) }, () =>
        {
            var settings = new Web.Operations.ChalkerSettings(new("https://chalker.example"), null!, null!, TimeZoneInfo.Utc, [], 0) with { WarmupEnabled = warmups };
            var page = new PrPlanModel(null!, null!, Movements, null!, null!, settings, null!, null!, null!, null!, null!);
            PrPlanModel.Pick[] chosen = [.. picks.Select(p =>
            {
                var (lift, seed) = (Lift(p.Lift), Movements.Find(Domain.Movement.KeyOf(p.Lift))!);
                var cap = p.Reps == 1 || seed.Drop ? PrPlanModel.OneRepMaxCapMinutes : PrPlanModel.RepsCapMinutes;
                return new PrPlanModel.Pick(lift, seed, p.Reps, Beat.Of(lift, p.Reps, Lifts, records, Movements, Today), Domain.PrAttempts.For(lift, seed, p.Reps, Lifts, records, Movements, Today), cap, null, null);
            })];
            SessionTextData.Set(page, nameof(PrPlanModel.Picks), chosen);
            var parts = (List<PartForm>)typeof(PrPlanModel).GetMethod("Proposal", Hidden)!.Invoke(page, null)!;
            return new
            {
                picks = chosen.Select(p => new { p.Reps, p.Beat, p.CapMinutes }),
                parts = parts.Select(p => new { p.Type, p.FirstPrSearch, lifts = p.LiftList(), p.ForceCapMin, p.Sets }),
            };
        });

    private static object Tiles(RepMaxRecord[] records, Sex? sex)
    {
        var page = new Web.Pages.Prs.RenfoModel(null!, Movements, null!, null!, new Keys<Prs>(), SessionTextData.Texts<Common>());
        T Call<T>(string method, params object?[] arguments) => (T)typeof(Web.Pages.Prs.RenfoModel).GetMethod(method, Hidden)!.Invoke(page, arguments)!;
        return MovementCatalogue.Families.SelectMany(family => Movements.All.Where(s => s.IsLift && s.SupportedBy.Count > 0 && s.Family == family)).Select(seed =>
        {
            var lift = Lifts.Single(l => l.NameKey == Domain.Movement.KeyOf(seed.Name));
            var max = LiftStart.Of(lift, Lifts, records, Movements, Today, sex)!;
            var note = Call<LiftTagView>("Note", lift, Lifts, records, max, Today);
            return new { lift = seed.Name, note.Sign, note.Text, line = Call<string>("MaxLine", seed, max) };
        });
    }
}
