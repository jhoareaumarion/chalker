using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// Which movement of the seed a name stands for, when the app completes the movements its athlete added: each name and
/// alias of the seed, read as the site reads a name on a whiteboard.
/// </summary>
internal sealed class MovementSeeds : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        var aliases = MovementAliases.Load();
        var choices = new MovementChoices(MadeUp.Movements.All.Select(m => Movement.Seeded(m.Name, m.IsLift, MadeUp.Created)), MadeUp.Movements);
        // The aliases as a search compares them, and the names written otherwise: capitals, a plural, no hyphen.
        var names = MadeUp.Movements.All
            .SelectMany(m => aliases.KeysOf(m.Name).Concat([m.Name.ToUpperInvariant(), m.Name.Replace('-', ' ') + "s", $" {m.Name} "]))
            .Concat(["Tractions Sautées", "Développé couché", "Pull ups", "PUs", "DUs", "HSPU", "pu", "s", "", "Inconnu", "Tirage du mercredi", "Pull-up lesté"])
            .Distinct(StringComparer.Ordinal);

        foreach (var name in names)
        {
            yield return new($"Stands for: \"{name}\"", new { name }, () => new { movement = MovementMatcher.Find(name, choices, aliases)?.Name });
        }
    }
}
