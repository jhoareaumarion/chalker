namespace Chalker.Domain;

/// <summary>
/// The declaration mode of the first arrival (#446, ADR 0044): one tap marks a skill with every prerequisite it is
/// missing, or removes it with every achieved skill that depends on it.
/// </summary>
public static class SkillDeclaration
{
    /// <summary>
    /// What a tap on a skill that is not achieved marks: the skill, then every skill it requires, directly or not, in
    /// any skillset, that is not achieved yet (a started one included). Empty when the skill is already achieved.
    /// </summary>
    public static IReadOnlyList<Skill> ToMark(SkillCatalogue catalogue, SkillProgress progress, string key)
    {
        if (progress.Achieved.Contains(key))
        {
            return [];
        }

        var marked = new List<Skill>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var waiting = new Queue<string>([key]);
        while (waiting.TryDequeue(out var next))
        {
            if (!seen.Add(next))
            {
                continue;
            }

            // An achieved prerequisite stays as it is, but what it requires is still looked at.
            var skill = catalogue.Get(next);
            if (!progress.Achieved.Contains(next))
            {
                marked.Add(skill);
            }

            foreach (var required in skill.Requires)
            {
                waiting.Enqueue(required);
            }
        }

        return marked;
    }

    /// <summary>
    /// What a tap on an achieved skill removes: the skill, then every achieved skill that requires it, directly or
    /// not. A started skill that depends on it keeps its level. Empty when the skill is not achieved.
    /// </summary>
    public static IReadOnlyList<Skill> ToRemove(SkillCatalogue catalogue, SkillProgress progress, string key)
    {
        if (!progress.Achieved.Contains(key))
        {
            return [];
        }

        var removed = new List<Skill>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var waiting = new Queue<string>([key]);
        while (waiting.TryDequeue(out var next))
        {
            if (!seen.Add(next) || !progress.Achieved.Contains(next))
            {
                continue;
            }

            removed.Add(catalogue.Get(next));
            foreach (var dependant in catalogue.LeadsTo(next))
            {
                waiting.Enqueue(dependant.Key);
            }
        }

        return removed;
    }
}
