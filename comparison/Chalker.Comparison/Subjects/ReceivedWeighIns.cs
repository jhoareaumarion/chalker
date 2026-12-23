using System.Globalization;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The values of one read of a scale, grouped by instant (ADR 0058): <see cref="ReceivedWeighIn.Group"/>.</summary>
internal sealed class ReceivedWeighIns : Subject
{
    private const string Weight = ReceivedValue.Weight, Fat = ReceivedValue.FatMass, Muscle = ReceivedValue.MuscleMass;

    private static readonly DateTimeOffset At = new(2026, 12, 4, 0, 42, 10, TimeSpan.FromHours(1));

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("Nothing");
        yield return Of("Two weigh-ins, their values mixed, one of a type not read", new(At, Fat, 11.9051), new(At.AddDays(1), Weight, 75), new(At, Weight, 74.5249), new(At, "bone_mass", 3), new(At, Muscle, 59.48));
        yield return Of("The same instant with two offsets, the first given is kept", new(At, Weight, 74), new(At.ToUniversalTime(), Fat, 12));
        yield return Of("The last of two values of a type", new(At, Weight, 74), new(At, Weight, 75));
        yield return Of("No weight", new(At, Fat, 12), new(At, Muscle, 60));

        // A double is not the decimal it is written as: 74.525 is a little over the half, 74.535 a little under, 74.125 exactly on it.
        foreach (var value in new[] { 74.125, 74.375, 74.525, 74.535, 74.005, 19.99, 19.994, 19.995, 20, 300, 300.004, 300.005, 300.01, 999999.5, 1000000, -1000000, -74, 1e300, 0 })
        {
            yield return Of($"A weight of {value.ToString("R", CultureInfo.InvariantCulture)}", new ReceivedValue(At, Weight, value));
        }

        foreach (var type in new[] { Fat, Muscle })
        {
            foreach (var value in new[] { -0.01, -0.004, 0, 300, 300.01, 2000000 })
            {
                yield return Of($"{type} of {value.ToString("R", CultureInfo.InvariantCulture)}", new(At, Weight, 74), new(At, type, value));
            }
        }

        yield return Of("Two weigh-ins out of bounds, and one kept", new(At, Weight, 10), new(At.AddDays(1), Weight, 70), new(At.AddDays(2), Weight, 400));
    }

    private static Case Of(string name, params ReceivedValue[] values) => new(name, new { values }, () =>
    {
        var (weighIns, outOfRange) = ReceivedWeighIn.Group(values);
        return new { weighIns, outOfRange };
    });
}
