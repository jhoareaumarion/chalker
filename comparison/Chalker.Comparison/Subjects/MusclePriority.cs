using System.Globalization;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>Which muscles to strengthen first (ADR 0039): <see cref="Domain.MusclePriority"/>.</summary>
internal sealed class MusclePriority : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        foreach (var (volume, fatigue) in new[]
                 {
                     (0m, 0m), (10, 0), (25, 0), (0, 10), (0, 25), (25, 25), (5, 0), (0, 5), (5, 5), (4, 0), (4.000001m, 0), (4.00001m, 0), (7, 0), (7.00001m, 0), (9, 0), (9.00001m, 0), (9.1m, 0),
                     (3.3333333333333333333333333333m, 1.6666666666666666666666666667m), (2.5m, 2), (2.5m, 2.0000001m),
                 })
        {
            yield return Of(string.Create(CultureInfo.InvariantCulture, $"A volume of {volume} and a fatigue of {fatigue}"), new() { ["quads"] = volume }, new() { ["quads"] = fatigue });
        }

        yield return Of("Nothing trained, nothing fatigued", [], []);
        yield return Of("Muscles of the volume only, of the fatigue only, and of both", new() { ["forearms"] = 5, ["quads"] = 8, ["abs"] = 1 }, new() { ["delts"] = 5, ["quads"] = 2, ["abs"] = 9.5m });
        yield return Of("Every muscle trained enough", MovementCatalogue.Muscles.ToDictionary(m => m, _ => 10m), []);
        yield return Of("Every muscle fatigued", [], MovementCatalogue.Muscles.ToDictionary(m => m, _ => 9.1m));
    }

    private static Case Of(string name, Dictionary<string, decimal> volume, Dictionary<string, decimal> fatigue) =>
        new(name, new { volume, fatigue, muscles = MovementCatalogue.Muscles }, () => new
        {
            quads = Domain.MusclePriority.Of(volume.GetValueOrDefault("quads"), fatigue.GetValueOrDefault("quads")),
            levels = Domain.MusclePriority.Levels(volume, fatigue),
        });
}
