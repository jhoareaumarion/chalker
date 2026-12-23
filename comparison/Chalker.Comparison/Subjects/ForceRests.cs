using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// Whether a Force part is a PR attempt, and the rests a run plays in it (ADR 0045): <see cref="Domain.PrAttempts.IsAttempt"/>
/// and <see cref="Domain.ForceRests"/>.
/// </summary>
internal sealed class ForceRests : Subject
{
    private static readonly DateTime Evening = new(2026, 12, 12, 18, 30, 0);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("The ramp of a PR at 1 rep", "Back squat", W(5, "52,5"), W(3, "72,5"), W(1, "90"), S(1, "100"), S(1, "105"), S(1, "107,5"));
        yield return Of("The ramp of a PR at 3 reps", "Deadlift", W(5, "60"), W(3, "85"), W(2, "102,5"), S(3, "117,5"), S(3, "122,5"));
        yield return Of("The ramp of a PR at 5 reps", "Deadlift", W(5, "60"), S(5, "100"), S(5, "105"));
        yield return Of("The ramp of a PR of a lift that is dropped", "Snatch", W(3, "40"), W(2, "55"), W(1, "65"), W(1, "70"), S(1, "77,5"), S(1, "80"), S(1, "82,5"));
        yield return Of("The ramp of an estimate", "Back squat", W(3, "45"), W(2, "62,5"), W(1, "72,5"), S(5, "80"), S(5, "85"), S(5, "90"), S(5, "92,5"), S(5, "95"));
        yield return Of("Two loads alike in a row, not all of them", "Back squat", W(5, "20"), S(1, "22,5"), S(1, "22,5"), S(1, "25"));
        yield return Of("The last two loads alike", "Back squat", W(5, "20"), S(1, "22,5"), S(1, "25"), S(1, "25"));

        yield return Of("Work sets without a warm-up", "Back squat", S(5, "100"), S(5, "105"));
        yield return Of("A warm-up set after a work set", "Back squat", W(5, "50"), S(1, "100"), W(3, "60"), S(1, "105"));
        yield return Of("One work set", "Back squat", W(5, "50"), S(1, "100"));
        yield return Of("Warm-up sets only", "Back squat", W(5, "50"), W(3, "60"));
        yield return Of("All the loads alike", "Back squat", W(5, "50"), S(5, "100"), S(5, "100"), S(5, "100"));
        yield return Of("A load that goes down, then up", "Back squat", W(5, "50"), S(1, "100"), S(1, "95"), S(1, "105"));
        yield return Of("Reps that change", "Back squat", W(5, "50"), S(3, "100"), S(1, "105"));
        yield return Of("Two reps", "Back squat", W(5, "50"), S(2, "100"), S(2, "105"));
        yield return Of("One set", "Back squat", S(1, "100"));
        yield return Of("Two lifts", "Back squat", ["Clean"], false, "1", W(5, "50"), S(1, "100"), S(1, "105") with { Lift = 1 });
        yield return Of("Done twice", "Back squat", [], false, "2", W(5, "52,5"), S(1, "100"), S(1, "105"));

        yield return Of("The search of a first PR", "Back squat", [], true, "1", W(10, "20"), S(3, "30"));
        yield return Of("The search of a first PR, with its next sets", "Bench press", [], true, "1", W(10, "20"), S(3, "25"), S(3, "30"), S(3, "32,5"));
        yield return Of("The first single of a lift that is dropped", "Snatch", W(3, "20"), S(1, "30"));
        yield return Of("The same sets of a lift that is not", "Back squat", W(3, "20"), S(1, "30"));
        yield return Of("A first single after more than the bar", "Snatch", W(3, "22,5"), S(1, "30"));
        yield return Of("A first single without a warm-up", "Snatch", S(3, "20"), S(1, "30"));
        yield return Of("A first set of 3 of a lift that is dropped", "Snatch", W(3, "20"), S(3, "30"));
        yield return Of("The bar, then a warm-up single", "Snatch", W(3, "20"), W(1, "30"));
        yield return Of("The bar, a single, then another", "Snatch", W(3, "20"), S(1, "30"), S(1, "30"));
    }

    private static SetFields W(int reps, string load) => S(reps, load) with { Warmup = true };

    private static SetFields S(int reps, string load) => new($"{reps}", load);

    private static Case Of(string name, string lift, params SetFields[] sets) => Of(name, lift, [], false, "1", sets);

    /// <summary>The sets in the order of the database, which has none; then the rests of an attempt, and of a Renfo proposed for the lift.</summary>
    private static Case Of(string name, string lift, string[] others, bool search, string times, params SetFields[] sets)
    {
        var fields = new PartFields(PartType.Strength, null, Times: times, CapMinutes: "20", FirstPrSearch: search, Lifts: [MadeUp.Lift(lift).Id, .. others.Select(o => (Guid?)MadeUp.Lift(o).Id)], Sets: sets);
        var part = (StrengthPart)MadeUp.Plan(Evening, fields).Parts.Single();
        part.Sets.Reverse();
        var seed = MadeUp.Movements.Find(Movement.KeyOf(lift))!;
        return new(name, new { lift, part }, () => new
        {
            isAttempt = Domain.PrAttempts.IsAttempt(part),
            rests = Domain.ForceRests.Of(part, seed, proposed: false),
            proposed = Domain.ForceRests.Of(part, seed, proposed: true),
        });
    }
}
