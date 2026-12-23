using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>What a tap marks or removes, for every skill of the tree: <see cref="SkillDeclaration"/>.</summary>
internal sealed class SkillDeclarations : Subject
{
    private static readonly SkillCatalogue Tree = MadeUp.Skills;

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A new athlete", []);
        yield return Of("Every skill achieved", Tree.All.ToDictionary(s => s.Key, s => s.Full));
        yield return Of("Every skill started", Tree.All.ToDictionary(s => s.Key, s => s.Full - 1));

        // Achieved skills whose prerequisites are not, and the other way round.
        foreach (var (step, rest) in new[] { (2, 0), (2, 1), (3, 0), (3, 1), (5, 2), (7, 3) })
        {
            yield return Of($"One skill in {step} missing, from the {rest + 1}", Levels((i, s) => i % step == rest ? null : s.Full));
            yield return Of($"One skill in {step} achieved, from the {rest + 1}", Levels((i, s) => i % step == rest ? s.Full : null));
        }

        yield return Of("Achieved and started in turn", Levels((i, s) => i % 4 == 0 ? Math.Max(s.Full - 1, 0) : s.Full));
        foreach (var skillset in Tree.Skillsets)
        {
            yield return Of($"Only the skillset {skillset.Key}", skillset.Skills.ToDictionary(s => s.Key, s => s.Full));
            yield return Of($"Every skillset but {skillset.Key}", Tree.All.Where(s => s.Skillset != skillset.Key).ToDictionary(s => s.Key, s => s.Full));
        }
    }

    private static Dictionary<string, int> Levels(Func<int, Skill, int?> level) =>
        Tree.All.Select((s, i) => (s.Key, Level: level(i, s))).Where(l => l.Level is not null).ToDictionary(l => l.Key, l => l.Level!.Value);

    private static Case Of(string name, Dictionary<string, int> levels) =>
        new(name, new { levels }, () =>
        {
            var progress = new SkillProgress(Tree, levels);
            return Tree.All.Select(s => new
            {
                key = s.Key,
                mark = SkillDeclaration.ToMark(Tree, progress, s.Key).Select(m => m.Key),
                remove = SkillDeclaration.ToRemove(Tree, progress, s.Key).Select(r => r.Key),
            }).ToList();
        });
}
