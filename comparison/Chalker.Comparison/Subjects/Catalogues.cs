using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// Every entry of the catalogues of the site, as it reads <c>seed/</c>, and what an entry says of itself. The tests of
/// the app build their catalogues from these inputs.
/// </summary>
internal sealed class Catalogues : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        foreach (var movement in MadeUp.AllMovements)
        {
            var seed = MadeUp.Movements.Find(movement.NameKey);
            yield return new($"Movement {movement.Name}", new { movement, seed }, () => new
            {
                key = Movement.KeyOf(movement.Name),
                isSeeded = movement.IsSeeded,
                gesture = seed?.Gesture,
                defaultUnit = seed?.DefaultUnit,
                isLoadedHold = RenfoPlanner.IsLoadedHold(movement.Name),
                isHeldInEachHand = RenfoPlanner.IsHeldInEachHand(movement.Name),
                standards = Quantity.Units.Select(u => Standards.For(seed?.Implements, u.Unit)),
            });
        }

        foreach (var skill in MadeUp.Skills.All)
        {
            yield return new($"Skill {skill.Key}", new { skill }, () => new { full = skill.Full, leadsTo = MadeUp.Skills.LeadsTo(skill.Key).Select(s => s.Key) });
        }

        foreach (var benchmark in MadeUp.Benchmarks.All)
        {
            yield return new($"Benchmark {benchmark.Key}", new { benchmark }, () => new
            {
                found = MadeUp.Benchmarks.Find(benchmark.Key)?.Name,
                loads = Enum.GetValues<BenchmarkLevel>().Select(level => benchmark.Version(level).Lines.Select(l => new { women = l.Load?.For(Sex.Women), men = l.Load?.For(Sex.Men) })),
                fits = MadeUp.Sessions().Select(s => new { session = s.Name, parts = s.Session.Parts.Select(benchmark.Fits) }),
            });
        }

        foreach (var place in MadeUp.Places.All)
        {
            yield return new($"Place {place.Key}", new { place }, () => new { place.Name });
        }

        yield return new("Benchmarks that are not in the catalogue", new { unknown = new[] { null, "", "Fran", "constructor" } }, () => new string?[] { null, "", "Fran", "constructor" }.Select(MadeUp.Benchmarks.Find));
    }
}
