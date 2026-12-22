namespace Chalker.Domain;

/// <summary>
/// One athlete on the tree (#15): the level reached on each skill and the states that follow. A skill no longer in the
/// tree is ignored (#29).
/// </summary>
public sealed class SkillProgress
{
    private readonly Dictionary<string, int> _levels;

    public SkillProgress(SkillCatalogue catalogue, IReadOnlyDictionary<string, int> levels)
    {
        // A stored level above the goal is the goal: a full unlock.
        _levels = catalogue.All.Where(s => levels.ContainsKey(s.Key))
            .ToDictionary(s => s.Key, s => Math.Min(levels[s.Key], s.Full), StringComparer.Ordinal);
        Achieved = catalogue.All.Where(s => _levels.GetValueOrDefault(s.Key) == s.Full).Select(s => s.Key).ToHashSet(StringComparer.Ordinal);
        Started = _levels.Keys.Where(k => !Achieved.Contains(k)).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>The skills fully unlocked.</summary>
    public IReadOnlySet<string> Achieved { get; }

    /// <summary>The skills with a level below the goal.</summary>
    public IReadOnlySet<string> Started { get; }

    /// <summary>The level reached, or null.</summary>
    public int? LevelOf(Skill skill) => _levels.TryGetValue(skill.Key, out var level) ? level : null;

    /// <summary>
    /// A level says it: achieved at the goal, else first rep or in progress. Without one, available if every
    /// prerequisite is achieved (or there is none), otherwise locked.
    /// </summary>
    public SkillState StateOf(Skill skill) =>
        LevelOf(skill) is { } level ? StateAt(skill, level)
        : skill.Requires.All(Achieved.Contains) ? SkillState.Available
        : SkillState.Locked;

    /// <summary>
    /// The next skill to work on (ADR 0064 section 4): in the first of <paramref name="skillsets"/> (the athlete's order)
    /// that has something to work on, the started skill closest to its goal, else its first available skill, both in
    /// tree order on a tie; a complete skillset is skipped. Null when every skill is achieved.
    /// </summary>
    public Skill? Next(IEnumerable<Skillset> skillsets)
    {
        foreach (var skillset in skillsets)
        {
            var next = skillset.Skills.Where(s => Started.Contains(s.Key)).OrderByDescending(s => (decimal)_levels[s.Key] / s.Full).FirstOrDefault()
                ?? skillset.Skills.FirstOrDefault(s => StateOf(s) == SkillState.Available);
            if (next is not null)
            {
                return next;
            }
        }

        return null;
    }

    /// <summary>The state of a skill at one of its levels.</summary>
    public static SkillState StateAt(Skill skill, int level) =>
        level >= skill.Full ? SkillState.Achieved
        : level <= skill.Levels[0] ? SkillState.FirstRep
        : SkillState.InProgress;
}
