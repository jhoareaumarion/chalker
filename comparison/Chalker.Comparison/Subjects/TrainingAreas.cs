using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>What can be done in an area: <see cref="TrainingArea.Allows"/>.</summary>
internal sealed class TrainingAreas : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        // The areas of the seed; one without a barbell; one where nothing is dropped but any load is lifted.
        TrainingArea[] areas =
        [
            .. MadeUp.Places.All.SelectMany(p => p.Areas),
            new("no-bar", "Sans barre", ["dumbbell", "box"], MaxBarbellKg: 60),
            new("quiet", "Au calme", ["barbell", "dumbbell"], NoDrop: true),
        ];
        decimal?[] loads = [null, 0m, 59.99m, 60m, 60.01m];
        foreach (var area in areas)
        {
            yield return new($"Area {area.Key}", new { area, loads }, () => MadeUp.Movements.All
                .Select(m => new { m.Name, allowed = loads.Select(kg => area.Allows(m, kg)) }));
        }
    }
}
