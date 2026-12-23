using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>The movements as the entry of a session offers them, their search, and what a name on a whiteboard stands for.</summary>
internal sealed class MovementsToChoose : Subject
{
    private static readonly MovementChoices Choices = new(MadeUp.AllMovements, MadeUp.Movements);

    protected override IEnumerable<Case> Cases()
    {
        foreach (var movement in MadeUp.AllMovements)
        {
            yield return new("Offered: " + movement.Name, new { find = movement.Id }, () => Choices.Find(movement.Id.ToString()) is { } m
                ? new { choice = new { m.Id, m.Name, m.IsLift, m.Group, m.DefaultUnit, m.Implements, m.IsRest, m.NoUnit }, m.IsBell, m.LoadInKg, m.TakesReps }
                : null);
        }

        yield return new("Offered: a movement that is not there", new { find = "x" }, () => Choices.Find("x"));
        yield return new("Lists", new { }, () => new
        {
            all = Choices.All.Select(m => m.Name),
            lifts = Choices.Lifts.Select(m => m.Name),
            MovementChoices.GroupOrder,
        });

        // Movements that the catalogue does not know, or knows by the name of another.
        foreach (var (name, movement) in new[]
        {
            ("a lift of an athlete", Movement.AddedBy(MadeUp.Id("Someone"), "Soulevé maison", true, MadeUp.Created)),
            ("a lift of an athlete, by a name of the seed", Movement.AddedBy(MadeUp.Id("Someone"), "Burpee", true, MadeUp.Created)),
            ("a movement of an athlete, by a name of the seed", Movement.AddedBy(MadeUp.Id("Someone"), "Burpee", false, MadeUp.Created)),
            ("a lift of the seed, which has no unit", Movement.Seeded("Burpee", true, MadeUp.Created)),
            ("a movement of the seed, no longer in it", Movement.Seeded("Disparu", false, MadeUp.Created)),
        })
        {
            MadeUp.WithId(movement, name);
            yield return new("Offered: " + name, new { movement }, () => new { choice = new MovementChoices([movement], MadeUp.Movements).All.Single() is var m ? new { m.Id, m.Name, m.IsLift, m.Group, m.DefaultUnit, m.Implements, m.IsRest, m.NoUnit } : null });
        }

        foreach (var unit in Enum.GetValues<QuantityUnit>())
        {
            yield return new($"Takes reps: {unit}", new { unit }, () => new { takesReps = new MovementChoice(Guid.Empty, "Gainage", false, "core", unit).TakesReps });
        }

        foreach (var query in (string?[])[null, "", " ", "-", "row", "PULL UP", "pull-up", "pullup", "Développé", "é", "squat", "box ju", "zzz"])
        {
            yield return new($"Searched: \"{query}\"{(query is null ? ", null" : "")}", new { query }, () => new { groups = Choices.Search(query).Select(g => new { g.Group, movements = g.Movements.Select(m => m.Name) }) });
        }

        foreach (var text in (string[])["Développé Couché", "ÇA-et là", "Œuf", "ΣΑΣ", "İ", "a\u00a0b\u202fc\u200bd\ufeffe", "e\u0301", "ﬁ", "💪 Bras"])
        {
            yield return new($"Folded: {text}", new { text }, () => new { key = MovementChoices.SearchKey(text) });
        }

        var aliases = MovementAliases.Load();
        foreach (var name in (string[])["Burpee", " burpees ", "BURPEES", "Pull ups", "Tractions", "traction", "KBS", "DU", "dus", "PU", "PUs", "HSPU", "C2B", "T2B", "Dips", "abs", "ass", "s", "", "Inconnu", "Thrusters", "Back squat", "Lunges", "fente"])
        {
            foreach (var context in (string[])["", "21-15-9 Tractions, barre", "Pompes au sol", "Pompes et tractions, pull-up, push-up", "Haltère 22,5", "Haltère et kettlebell"])
            {
                yield return new($"Read: \"{name}\" in \"{context}\"", new { name, context }, () =>
                {
                    var (choice, options) = MovementMatcher.Resolve(name, context, Choices, aliases);
                    return new { choice = choice?.Name, options = options.Select(o => o.Name) };
                });
            }
        }
    }
}
