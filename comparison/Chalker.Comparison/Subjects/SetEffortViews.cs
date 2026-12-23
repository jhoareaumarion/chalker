using Chalker.Domain;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>What the effort of a set shows (ADR 0021), and a 1RM as shown (ADR 0020): <see cref="SetEffortView"/>.</summary>
internal sealed class SetEffortViews : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        foreach (var basis in Enum.GetValues<EffortOf>())
        {
            yield return Of($"Of a {basis}", basis, 100, 5, 0m, 60m, 100m);
        }

        yield return Of("A percentage on a half, and a fill on a half", EffortOf.Max, 200, 3, 0.01m, 0.99m, 1m, 4.99m, 5m, 14.99m, 15m, 25m, 164.99m, 165m, 173m, 174.99m, 175m, 185m, 194.99m, 195m, 199m, 200m, 201m, 205m, 500m);
        yield return Of("Against a 1RM that is not a whole number", EffortOf.Max, 57.5m * 35 / 30, 5, 20m, 42.5m, 57.5m, 67m, 67.08m, 67.09m, 70m);

        decimal[] loads = [0.24m, 0.25m, 67.083333m, 72.24m, 72.25m, 72.74m, 72.75m, 100m, 101.3m, 57.5m * 35 / 30];
        yield return new("A 1RM as shown", new { loads }, () => loads.Select(SetEffortView.Rounded));
    }

    private static Case Of(string name, EffortOf basis, decimal maxKg, int reps, params decimal[] loads) => new(name, new { basis, maxKg, reps, loads }, () =>
        loads.Select(load => SetEffortView.Of(reps, load, maxKg, basis) is { } v ? new { v.Percent, v.Fill, v.Zone, v.Basis } : null));
}
