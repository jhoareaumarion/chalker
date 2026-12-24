using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>Where an athlete stands on the tree, and their next skill: <see cref="SkillProgress"/>.</summary>
internal sealed class SkillProgresses : Subject
{
    private static readonly SkillCatalogue Tree = MadeUp.Skills;

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A new athlete", []);
        yield return Of("The rope first", [], "rope");
        yield return Of("The started skill closest to its goal", new() { ["ring-row"] = 10, ["box-pull-up"] = 3, ["single-leg-box-pull-up"] = 4 });
        yield return Of("Two skills as close to their goal", new() { ["ring-row"] = 10, ["box-pull-up"] = 4, ["single-leg-box-pull-up"] = 3 });
        yield return Of("A started skill before an available one", new() { ["double-under"] = 1 }, "rope");
        yield return Of("A complete skillset", Tree.Skillsets.Single(f => f.Key == "legs").Skills.ToDictionary(s => s.Key, s => s.Full), "legs");
        yield return Of("Every skill", Tree.All.ToDictionary(s => s.Key, s => s.Full));
        yield return Of("Every first rep", Tree.All.ToDictionary(s => s.Key, s => s.Levels[0]), "core", "cardio");
        yield return Of("Below the first level, above the goal", new() { ["ring-row"] = 0, ["push-up"] = 1000, ["air-squat"] = 19 });
        yield return Of("A skill no longer in the tree", new() { ["gone"] = 3, ["constructor"] = 1, ["ring-row"] = 5 });

        // Marking or removing a skill writes that one alone: these show where its prerequisites and dependants stand then.
        var muscleUp = Tree.Get("ring-muscle-up");
        yield return Of("A locked skill marked: its prerequisites stay as they were", new() { [muscleUp.Key] = muscleUp.Full });
        yield return Of("A skill marked, and the one after it started", new() { ["ring-row"] = 10, ["box-pull-up"] = 3 });
        yield return Of("The same, the first one removed: what was started keeps its level", new() { ["box-pull-up"] = 3 });
        yield return Of("The same, the second one achieved and the first removed", new() { ["box-pull-up"] = Tree.Get("box-pull-up").Full });

        // Every level of a skill, one below and one above.
        var skill = Tree.Get("ring-row");
        yield return new("Each level of a skill", new { key = skill.Key, reached = Enumerable.Range(0, skill.Full + 2) },
            () => Enumerable.Range(0, skill.Full + 2).Select(level => SkillProgress.StateAt(skill, level)));
    }

    private static Case Of(string name, Dictionary<string, int> levels, params string[] first)
    {
        var order = first.Concat(Tree.Skillsets.Select(f => f.Key)).Distinct().ToList();
        return new(name, new { levels, order }, () =>
        {
            var progress = new SkillProgress(Tree, levels);
            return new
            {
                achieved = progress.Achieved,
                started = progress.Started,
                skills = Tree.All.Select(s => new { level = progress.LevelOf(s), state = progress.StateOf(s) }),
                next = progress.Next(order.Select(key => Tree.Skillsets.Single(f => f.Key == key)))?.Key,
            };
        });
    }
}
