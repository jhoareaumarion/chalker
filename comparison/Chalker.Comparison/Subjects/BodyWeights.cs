using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// A weight typed then corrected, and one received, received again and deleted: <see cref="BodyWeight"/>. The day and the
/// time are those written in the instants, whose offset is the one of the athlete, or of the scale.
/// </summary>
internal sealed class BodyWeights : Subject
{
    private static readonly DateOnly Today = new(2026, 12, 20);

    // 23:30:15 the day before, in UTC.
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 0, 30, 15, TimeSpan.FromHours(1));

    private static readonly ReceivedWeighIn Night = new(new(2026, 12, 4, 0, 42, 10, TimeSpan.FromHours(1)), 74.52m, 11.9m, 59.48m);

    protected override IEnumerable<Case> Cases()
    {
        yield return Typed("Typed for today, corrected the same day", Today, Now, Today, Now.AddHours(5));
        yield return Typed("Typed for today, moved to a past day", Today, Now, Today.AddDays(-2), Now.AddHours(5));
        yield return Typed("Typed for a past day, corrected the same day", Today.AddDays(-1), Now, Today.AddDays(-1), Now.AddHours(5));
        yield return Typed("Typed for a past day, moved to today", Today.AddDays(-1), Now, Today, Now.AddHours(5));
        yield return Typed("Typed today, corrected the next day", Today, Now, Today, Now.AddDays(1));
        yield return Typed("Typed in Auckland, already tomorrow in Paris", Today, Now.ToOffset(TimeSpan.FromHours(13)), Today, Now);

        yield return Received("Received again without a change", Night, Night);
        yield return Received("The same instant with another offset changes the day", Night, Night with { At = Night.At.ToUniversalTime() });
        yield return Received("Another weight", Night, Night with { WeightKg = 74.5m });
        yield return Received("Another fat mass", Night, Night with { FatMassKg = 12m });
        yield return Received("Another muscle mass", Night, Night with { MuscleMassKg = 59m });
        yield return Received("Another time", Night, Night with { At = Night.At.AddSeconds(1) });
        yield return Received("The same time the day after", Night, Night with { At = Night.At.AddDays(1) });
        yield return Received("No fat mass any more", Night, Night with { FatMassKg = null });
        yield return Received("Masses that come late", Night with { FatMassKg = null, MuscleMassKg = null }, Night);
        yield return Received("No masses, twice", Night with { FatMassKg = null, MuscleMassKg = null }, Night with { FatMassKg = null, MuscleMassKg = null });
        yield return Received("A scale five and a half hours ahead", Night with { At = Night.At.ToOffset(new TimeSpan(5, 30, 0)) }, Night);

        // The share of fat falls on a half: 12.5 % and 13.5 %, up both times.
        foreach (var fat in new[] { 0m, 9.99m, 10m, 10.8m })
        {
            yield return Received($"{fat.ToString(System.Globalization.CultureInfo.InvariantCulture)} kg of fat for 80 kg", Night with { WeightKg = 80m, FatMassKg = fat }, Night);
        }
    }

    private static Case Typed(string name, DateOnly on, DateTimeOffset now, DateOnly correctedTo, DateTimeOffset later) =>
        new(name, new { typed = new BodyWeightInput.Valid(74.5m, on), now, corrected = new BodyWeightInput.Valid(75m, correctedTo), later }, () =>
        {
            var weight = BodyWeight.Typed(new(74.5m, on), now);
            var corrected = MadeUp.WithId(BodyWeight.Typed(new(74.5m, on), now), "Weight");
            corrected.Correct(new(75m, correctedTo), later);
            return new { typed = weight, corrected, received = weight.Received, deleted = weight.Deleted, fatPercent = weight.FatPercent };
        });

    private static Case Received(string name, ReceivedWeighIn weighIn, ReceivedWeighIn again)
    {
        var later = Now.AddHours(1);
        BodyWeight Made() => MadeUp.WithId(BodyWeight.Receive(weighIn, Now), "Weight");
        return new(name, new { weighIn, now = Now, again, later }, () =>
        {
            var (updated, forgotten) = (Made(), Made());
            var changed = updated.Update(again, later);
            forgotten.Forget(later);
            var kept = Made();
            kept.Forget(later);
            return new
            {
                made = BodyWeight.Receive(weighIn, Now),
                updated = changed ? updated : null,
                forgotten,
                comesBack = kept.Update(again, later),
                received = updated.Received,
                deleted = new[] { updated.Deleted, forgotten.Deleted },
                fatPercent = new[] { Made().FatPercent, forgotten.FatPercent },
            };
        });
    }
}
