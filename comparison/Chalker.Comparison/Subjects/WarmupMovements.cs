using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The warm-up of every muscle, every two muscles and more, with everything and in each area.</summary>
internal sealed class WarmupMovements : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return new("The two lists", new { }, () => new { general = Domain.WarmupMovements.General, targeted = Domain.WarmupMovements.Targeted });

        TrainingArea?[] areas = [null, .. MadeUp.Places.All.SelectMany(p => p.Areas), new("empty", "Sans matériel", []), new("bar", "Barre fixe", ["pull-up-bar", "ski-erg"])];
        var muscles = MovementCatalogue.Muscles;
        foreach (var area in areas)
        {
            var where = area is null ? "anywhere" : $"in {area.Key}";
            yield return For($"No muscle, {where}", [], area);
            yield return For($"Every muscle, {where}", [.. muscles], area);
            yield return For($"Every muscle, the last first, {where}", [.. muscles.Reverse()], area);
            // Only Run works the calves; Inchworm works two of the three.
            yield return For($"One that a single general movement reaches, before the most, {where}", ["abs", "delts", "calves"], area);
            yield return For($"Muscles given twice, and one that does not exist, {where}", ["lats", "lats", "tail", "calves", "calves"], area);
            foreach (var (muscle, i) in muscles.Select((muscle, i) => (muscle, i)))
            {
                yield return For($"{muscle}, {where}", [muscle], area);
                foreach (var other in muscles.Skip(i + 1))
                {
                    yield return For($"{muscle} and {other}, {where}", [muscle, other], area);
                }
            }
        }
    }

    private static Case For(string name, string[] muscles, TrainingArea? area) =>
        new(name, new { muscles, area }, () => Domain.WarmupMovements.For(muscles, MadeUp.Movements, area));
}
