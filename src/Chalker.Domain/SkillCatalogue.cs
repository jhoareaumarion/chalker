using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Chalker.Domain;

/// <summary>A skill of <c>seed/skills.json</c>. <see cref="Requires"/> holds the keys of the skills that come before it.</summary>
/// <param name="Goal">The unbroken set that shows the skill is achieved, or null.</param>
/// <param name="Column">Its column in the drawing of its skillset, from 0.</param>
/// <param name="Row">A row lower than its rank, to fit the columns; null for the rank.</param>
public sealed record Skill(string Key, string Name, string Skillset, IReadOnlyList<string> Requires, int Column = 0, int? Row = null, SkillGoal? Goal = null)
{
    /// <summary>The movements that build towards it, the most useful first (ADR 0026).</summary>
    public IReadOnlyList<SkillSupport> SupportedBy { get; init; } = [];

    /// <summary>
    /// The bodyweight movements that stand in for <see cref="SupportedBy"/> where none of those can be done (#314, ADR
    /// 0034), the most useful first. Never proposed beside a movement of that list.
    /// </summary>
    public IReadOnlyList<SkillSupport> Fallbacks { get; init; } = [];

    /// <summary>
    /// The movements that are easier than the skill, the most useful first (#360, ADR 0035): what a transfer Renfo
    /// practises while the athlete has not done a first rep. Not counted among <see cref="SupportedBy"/> and never
    /// drawn by the die in their place.
    /// </summary>
    public IReadOnlyList<SkillRegression> Regressions { get; init; } = [];

    /// <summary>
    /// The amounts an athlete can record, in the unit of the goal, from the first rep up to <see cref="Full"/> (#15).
    /// </summary>
    public IReadOnlyList<int> Levels { get; init; } = [Goal?.Amount ?? 1];

    /// <summary>The level of a full unlock: the goal.</summary>
    public int Full => Levels[^1];

    /// <summary>
    /// No Renfo is planned for it (ADR 0035): a loaded session does not help it. It stays in the tree like any other.
    /// </summary>
    public bool NoRenfo { get; init; }
}

/// <summary>A movement that builds towards a skill: how much, and how well the link is supported.</summary>
public sealed record SkillSupport(string Movement, SupportLevel Level, SupportEvidence Evidence, bool Fallback = false);

/// <summary>
/// A regression of a skill: a movement of the catalogue, what it rests on, and an optional instruction for a movement
/// done differently (a lower box, a more upright body): a key whose French text the Renfo puts in the note of the part.
/// </summary>
public sealed record SkillRegression(string Movement, SupportEvidence Evidence, string? Instruction = null);

public enum SupportLevel
{
    Principal,
    Secondary,
    Support,
}

/// <summary>What a link rests on. Kept for a later page; not shown yet.</summary>
public enum SupportEvidence
{
    Training,
    WeakTraining,
    Emg,
    Coaching,
    Inference,
}

/// <summary>What a set of a skill counts.</summary>
public enum SkillGoalUnit
{
    Reps,
    RepsPerLeg,
    Seconds,
    Metres,
    Climbs,
}

/// <summary>An unbroken set to reach, such as 5 reps or 30 seconds. A guide: the athlete still marks the skill (ADR 0007).</summary>
public sealed record SkillGoal(int Amount, SkillGoalUnit Unit);

public sealed record Skillset(string Key, IReadOnlyList<Skill> Skills);

/// <summary>Where an athlete stands on a skill; derived, never stored (ADR 0007).</summary>
public enum SkillState
{
    Locked,
    Available,

    /// <summary>At the first level.</summary>
    FirstRep,

    /// <summary>Above the first level, below the goal.</summary>
    InProgress,

    /// <summary>At the goal: the only state that unlocks what follows.</summary>
    Achieved,
}

/// <summary>The skill tree, loaded from <c>seed/skills.json</c> at startup and held in memory (ADR 0007).</summary>
public sealed partial class SkillCatalogue
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly Dictionary<string, Skill> _byKey;

    private SkillCatalogue(IReadOnlyList<Skillset> skillsets)
    {
        Skillsets = skillsets;
        All = [.. skillsets.SelectMany(f => f.Skills)];
        _byKey = All.ToDictionary(s => s.Key, StringComparer.Ordinal);
    }

    /// <summary>Skillsets and their skills, in display order.</summary>
    public IReadOnlyList<Skillset> Skillsets { get; }

    public IReadOnlyList<Skill> All { get; }

    public Skill? Find(string key) => _byKey.GetValueOrDefault(key);

    public Skill Get(string key) => _byKey[key];

    /// <summary>The skills this one comes before, in display order.</summary>
    public IEnumerable<Skill> LeadsTo(string key) => All.Where(s => s.Requires.Contains(key));

    /// <summary>
    /// My level: the achieved skills that no other achieved skill follows, the top of each branch I climbed, in display order (#176).
    /// </summary>
    public IEnumerable<Skill> Level(IReadOnlySet<string> achieved) =>
        All.Where(s => achieved.Contains(s.Key) && !LeadsTo(s.Key).Any(next => achieved.Contains(next.Key)));

    /// <summary>Where an athlete stands, from the level stored for each skill.</summary>
    public SkillProgress Progress(IReadOnlyDictionary<string, int> levels) => new(this, levels);

    /// <summary>Reads and validates the seed file. Throws <see cref="InvalidCatalogueException"/> listing every problem.</summary>
    /// <param name="movements">When given, every supporting movement must be one of its movements.</param>
    public static SkillCatalogue Parse(string json, MovementCatalogue? movements = null)
    {
        SeedFile? file;
        try
        {
            file = JsonSerializer.Deserialize<SeedFile>(json, Json);
        }
        catch (JsonException e)
        {
            throw Invalid([$"The file is not valid: {e.Message}"]);
        }

        var errors = new List<string>();
        var skillsets = new List<Skillset>();
        var skillsetKeys = new HashSet<string>(StringComparer.Ordinal);
        var skills = new Dictionary<string, Skill>(StringComparer.Ordinal);
        foreach (var skillset in file?.Skillsets ?? [])
        {
            var skillsetKey = skillset.Key ?? "";
            if (!IsKey(skillsetKey) || !skillsetKeys.Add(skillsetKey))
            {
                errors.Add($"Skillset '{skillsetKey}': the key is a unique lower-case slug.");
            }

            var members = new List<Skill>();
            foreach (var entry in skillset.Skills ?? [])
            {
                var skill = new Skill(entry.Key ?? "", entry.Name ?? "", skillsetKey, entry.Requires ?? [], entry.Place?.Column ?? 0, entry.Place?.Row, entry.Goal) { SupportedBy = (entry.SupportedBy ?? []).Where(s => !s.Fallback).ToList(), Fallbacks = (entry.SupportedBy ?? []).Where(s => s.Fallback).ToList(), Regressions = entry.Regressions ?? [], NoRenfo = entry.NoRenfo ?? false };
                if (entry.Levels is { } levels)
                {
                    if (levels.Count == 0 || levels[0] < 1 || levels.Zip(levels.Skip(1)).Any(pair => pair.First >= pair.Second))
                    {
                        errors.Add($"'{skill.Key}': the levels are at least 1 and strictly increasing.");
                    }
                    else if (levels[^1] != skill.Goal?.Amount)
                    {
                        errors.Add($"'{skill.Key}': the last level is the amount of the goal.");
                    }
                    else
                    {
                        skill = skill with { Levels = levels };
                    }
                }

                if (!IsKey(skill.Key))
                {
                    errors.Add($"'{skill.Key}': a key is a lower-case slug of at most {SkillAchievement.KeyMaxLength} characters.");
                }
                else if (!skills.TryAdd(skill.Key, skill))
                {
                    errors.Add($"'{skill.Key}': the key is listed twice.");
                }

                if (string.IsNullOrWhiteSpace(skill.Name))
                {
                    errors.Add($"'{skill.Key}': a name is required.");
                }

                if (skill.Goal is { Amount: < 1 })
                {
                    errors.Add($"'{skill.Key}': the amount of the goal is at least 1.");
                }

                errors.AddRange(SupportProblems(skill, movements));
                errors.AddRange(RegressionProblems(skill, movements));
                members.Add(skill);
            }

            skillsets.Add(new Skillset(skillsetKey, members));
        }

        errors.AddRange(skills.Values.SelectMany(s => s.Requires.Where(r => !skills.ContainsKey(r)).Select(r => $"'{s.Key}': unknown prerequisite '{r}'.")));
        errors.AddRange(Cycles(skills));
        if (skills.Count == 0 && errors.Count == 0)
        {
            errors.Add("The file lists no skill.");
        }

        if (errors.Count > 0)
        {
            throw Invalid(errors);
        }

        var catalogue = new SkillCatalogue(skillsets);
        var layout = SkillTreeLayout.Problems(catalogue).ToList();
        return layout.Count > 0 ? throw Invalid(layout) : catalogue;
    }

    private static IEnumerable<string> SupportProblems(Skill skill, MovementCatalogue? movements)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var support in skill.SupportedBy.Concat(skill.Fallbacks))
        {
            var key = Movement.KeyOf(support.Movement ?? "");
            if (!seen.Add(key))
            {
                yield return $"'{skill.Key}': '{support.Movement}' is listed twice.";
            }
            else if (movements is not null && movements.Find(key) is null or { IsRest: true })
            {
                yield return $"'{skill.Key}': unknown movement '{support.Movement}'.";
            }
        }
    }

    /// <summary>
    /// A skill that can have a Renfo has regressions, each a movement of the catalogue listed once, with an instruction
    /// that is a slug; and a movement of its own name (the hyphens read as spaces), so that a part can hold the skill.
    /// </summary>
    private static IEnumerable<string> RegressionProblems(Skill skill, MovementCatalogue? movements)
    {
        // The fixtures of tests give no catalogue of movements, and none of regressions.
        if (movements is null)
        {
            yield break;
        }

        if (skill.NoRenfo)
        {
            if (skill.Regressions.Count > 0)
            {
                yield return $"'{skill.Key}': a skill without a Renfo has no regressions.";
            }

            yield break;
        }

        if (skill.Regressions.Count == 0)
        {
            yield return $"'{skill.Key}': a skill that can have a Renfo lists its regressions.";
        }

        var seen = new HashSet<(string, string?)>();
        foreach (var regression in skill.Regressions)
        {
            var key = Movement.KeyOf(regression.Movement ?? "");
            if (!seen.Add((key, regression.Instruction)))
            {
                yield return $"'{skill.Key}': the regression '{regression.Movement}' is listed twice.";
            }
            else if (movements is not null && movements.Find(key) is null or { IsRest: true })
            {
                yield return $"'{skill.Key}': unknown regression '{regression.Movement}'.";
            }

            if (regression.Instruction is { } instruction && !IsKey(instruction))
            {
                yield return $"'{skill.Key}': the instruction of '{regression.Movement}' is a lower-case slug.";
            }
        }

        if (movements is not null && movements.OfSkill(skill) is null)
        {
            yield return $"'{skill.Key}': no movement is named like the skill.";
        }
    }

    private static List<string> Cycles(Dictionary<string, Skill> skills)
    {
        var done = new HashSet<string>(StringComparer.Ordinal);
        var path = new HashSet<string>(StringComparer.Ordinal);
        var cycles = new List<string>();

        void Visit(string key)
        {
            if (done.Contains(key) || !skills.TryGetValue(key, out var skill))
            {
                return;
            }

            if (!path.Add(key))
            {
                cycles.Add($"'{key}': the prerequisites form a cycle.");
                return;
            }

            foreach (var required in skill.Requires)
            {
                Visit(required);
            }

            path.Remove(key);
            done.Add(key);
        }

        foreach (var key in skills.Keys)
        {
            Visit(key);
        }

        return cycles;
    }

    private static bool IsKey(string key) => key.Length <= SkillAchievement.KeyMaxLength && Slug().IsMatch(key);

    private static InvalidCatalogueException Invalid(IReadOnlyList<string> errors) => new("skill", errors);

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Slug();

    private sealed record SeedFile(List<SeedSkillset>? Skillsets);

    private sealed record SeedSkillset(string? Key, List<SeedSkill>? Skills);

    private sealed record SeedSkill(string? Key, string? Name, List<string>? Requires, SeedPlace? Place = null, SkillGoal? Goal = null, List<SkillSupport>? SupportedBy = null, List<int>? Levels = null, bool? NoRenfo = null, List<SkillRegression>? Regressions = null);

    private sealed record SeedPlace(int Column, int? Row = null);
}
