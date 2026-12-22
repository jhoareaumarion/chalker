using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Chalker.Domain;

/// <summary>The muscle levels of a movement, each a list of muscle ids in display order.</summary>
public sealed record MuscleLevels(IReadOnlyList<string> Principal, IReadOnlyList<string> Secondary, IReadOnlyList<string> Support);

/// <summary>A movement of <c>seed/movements.json</c>. A lift has a family; another movement has a group.</summary>
/// <param name="VariantOf">The key of its family of variants (ADR 0035), such as <c>row</c>; null for a movement alone in its family.</param>
/// <param name="Isolation">Works one joint: a proposed Renfo keeps it on the base prescription (ADR 0035).</param>
/// <param name="Power">Moved fast: a proposed Renfo gives it the power prescription, whatever the type of its skill (ADR 0035).</param>
/// <param name="SupportedBy">For a lift, the movements that raise its 1RM, the most useful first (ADR 0046, ADR 0026). Empty for a lift without a Renfo, and for any other movement.</param>
/// <param name="TechniqueLimited">A lift that technique limits more than strength: a Renfo of it says so (ADR 0046).</param>
/// <param name="Pattern">For a lift, its movement pattern, one of <see cref="MovementCatalogue.Patterns"/> (ADR 0045); null for a lift without one, which interferes with nothing.</param>
/// <param name="Contains">For a lift, the patterns it contains besides its own (a clean ends in a squat).</param>
/// <param name="InterferesWith">For a lift, the lifts it interferes with whatever the patterns say.</param>
/// <param name="Ladder">The key of the ladder of scaling it is a rung of, such as <c>push-up</c> (#305); null for a movement in none. Not <paramref name="VariantOf"/>, which groups without ordering.</param>
/// <param name="Rung">Its place on its ladder, from 1 for the easiest.</param>
/// <param name="PerSide">"arm" or "leg" for a movement done one side after the other, whose reps are those of each side (#995); null for any other.</param>
public sealed record SeedMovement(string Name, bool IsLift, string? Family, string? Group, MuscleLevels Muscles, QuantityUnit? Unit = null, IReadOnlyList<string>? Implements = null, bool IsRest = false, decimal? MaxRatio = null, bool Drop = false, string? VariantOf = null, bool Isolation = false, bool Power = false, IReadOnlyList<SkillSupport>? SupportedBy = null, bool TechniqueLimited = false, string? Pattern = null, IReadOnlyList<string>? Contains = null, IReadOnlyList<ExplicitInterference>? InterferesWith = null, string? Ladder = null, int? Rung = null, string? PerSide = null)
{
    /// <summary>The patterns this lift contains besides its own.</summary>
    public IReadOnlyList<string> Contains { get; init; } = Contains ?? [];

    /// <summary>The lifts this one interferes with by name, whatever the patterns say.</summary>
    public IReadOnlyList<ExplicitInterference> InterferesWith { get; init; } = InterferesWith ?? [];

    /// <summary>The movements that raise the 1RM of this lift, the most useful first. A lift is offered for a Renfo when this is not empty (ADR 0046).</summary>
    public IReadOnlyList<SkillSupport> SupportedBy { get; init; } = SupportedBy ?? [];

    /// <summary>
    /// What two variants of one gesture share and no other movement has: <see cref="VariantOf"/>, else a key of its own.
    /// A proposed Renfo holds at most one movement a gesture.
    /// </summary>
    public string Gesture => VariantOf ?? $"name:{Movement.KeyOf(Name)}";

    /// <summary>The unit a new quantity of this movement starts with (#92): its own, else kg for a lift.</summary>
    public QuantityUnit? DefaultUnit => Unit ?? (IsLift ? QuantityUnit.Kg : null);
}

/// <summary>A pair of lifts that interfere by name (ADR 0045): <see cref="Lift"/> is the other one, <see cref="Level"/> is "strong" or "moderate", <see cref="Reason"/> one of <see cref="LiftInterference.ExplicitReasons"/>.</summary>
public sealed record ExplicitInterference(string? Lift, string? Level, string? Reason);

/// <summary>
/// The seeded movements, loaded from <c>seed/movements.json</c> at startup and held in memory (ADR 0007, ADR 0013).
/// Only names and the lift flag are copied to the database; families and muscles are looked up here by name key.
/// </summary>
public sealed partial class MovementCatalogue
{
    /// <summary>Lift families, in the order the PR board shows them.</summary>
    public static readonly IReadOnlyList<string> Families = ["squat", "deadlift", "press", "clean", "snatch"];

    /// <summary>
    /// What a movement can be done with (#99, ADR 0016), in the order the equipment list shows them (#295). A movement
    /// may have several, such as a box and a dumbbell. A lift is done with the barbell without saying so.
    /// </summary>
    public static readonly IReadOnlyList<string> ImplementNames =
        ["barbell", "dumbbell", "kettlebell", "box", "rings", "pull-up-bar", "light-band", "medium-band", "heavy-band", "wall",
            "wall-ball-target", "rower", "ski-erg", "bike-erg", "echo-bike", "jump-rope", "pvc-pipe"];

    /// <summary>The movement patterns of the lifts (ADR 0045, <c>lift-interference.md</c>).</summary>
    public static readonly IReadOnlyList<string> Patterns = ["squat", "hinge", "clean", "snatch", "overhead-press", "jerk", "horizontal-press"];

    /// <summary>Groups of the other movements, in the order the movement picker shows them.</summary>
    public static readonly IReadOnlyList<string> Groups = ["cardio", "gymnastics", "weights", "rest"];

    /// <summary>The muscle groups of the muscle map.</summary>
    public static readonly IReadOnlyList<string> Muscles =
        ["quads", "glutes", "hamstrings", "calves", "erectors", "abs", "lats", "traps", "pecs", "delts", "biceps", "triceps", "forearms"];

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly Dictionary<string, SeedMovement> _byKey;
    private readonly Dictionary<string, IReadOnlyList<SeedMovement>> _ladders;

    private MovementCatalogue(IReadOnlyList<SeedMovement> movements)
    {
        All = movements;
        _byKey = movements.ToDictionary(m => Movement.KeyOf(m.Name));
        _ladders = movements.Where(m => m.Ladder is not null).GroupBy(m => m.Ladder!).ToDictionary(g => g.Key, g => (IReadOnlyList<SeedMovement>)[.. g.OrderBy(m => m.Rung)]);
    }

    public IReadOnlyList<SeedMovement> All { get; }

    /// <summary>The seeded movement with this name key, if any.</summary>
    public SeedMovement? Find(string nameKey) => _byKey.GetValueOrDefault(nameKey);

    /// <summary>The rungs of the ladder of scaling that has this movement (#305), the easiest first; null for a movement in none.</summary>
    public IReadOnlyList<SeedMovement>? LadderOf(string nameKey) =>
        Find(nameKey)?.Ladder is { } ladder ? _ladders[ladder] : null;

    /// <summary>The movement of a skill, named like it, a hyphen reading as a space (Single-under, Single under) (#360).</summary>
    public SeedMovement? OfSkill(Skill skill) =>
        Find(Movement.KeyOf(skill.Name)) ?? _byKey.Values.FirstOrDefault(m => Movement.KeyOf(m.Name.Replace('-', ' ')) == Movement.KeyOf(skill.Name.Replace('-', ' ')));

    /// <summary>
    /// The ratios <see cref="OneRepMaxes.Of"/> takes for <paramref name="lift"/> (ADR 0020 rule 3), by movement id:
    /// its own and those of the seeded lifts of its family. Empty for a lift without a ratio.
    /// </summary>
    public IReadOnlyDictionary<Guid, decimal> RatiosFor(Movement lift, IEnumerable<Movement> lifts)
    {
        if (Seeded(lift) is not { MaxRatio: not null, Family: var family })
        {
            return new Dictionary<Guid, decimal>();
        }

        return lifts.Append(lift)
            .DistinctBy(m => m.Id)
            .Select(m => (m.Id, Seed: Seeded(m)))
            .Where(m => m.Seed?.Family == family && m.Seed!.MaxRatio is not null)
            .ToDictionary(m => m.Id, m => m.Seed!.MaxRatio!.Value);
    }

    private SeedMovement? Seeded(Movement movement) => movement.IsSeeded ? Find(movement.NameKey) : null;

    /// <summary>Reads and validates the seed file. Throws <see cref="InvalidCatalogueException"/> listing every problem.</summary>
    public static MovementCatalogue Parse(string json)
    {
        SeedFile? file;
        try
        {
            file = JsonSerializer.Deserialize<SeedFile>(json, Json);
        }
        catch (JsonException e)
        {
            throw new InvalidCatalogueException("movement", [$"The file is not valid: {e.Message}"]);
        }

        var errors = new List<string>();
        var movements = new List<SeedMovement>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in file?.Movements ?? [])
        {
            var name = entry.Name ?? "";
            var label = $"'{name}'";
            if (!Movement.IsValidName(name))
            {
                errors.Add($"{label}: a name has {Movement.NameMinLength} to {Movement.NameMaxLength} characters.");
            }
            else if (name != name.Trim())
            {
                errors.Add($"{label}: the name has leading or trailing spaces.");
            }
            else if (!keys.Add(Movement.KeyOf(name)))
            {
                errors.Add($"{label}: the name is listed twice (names are compared trimmed and case-insensitive).");
            }

            if (entry.Lift is null)
            {
                errors.Add($"{label}: 'lift' is required.");
            }
            else if (entry.Lift.Value)
            {
                if (entry.Family is null || !Families.Contains(entry.Family))
                {
                    errors.Add($"{label}: a lift needs a family among {string.Join(", ", Families)}.");
                }

                if (entry.Group is not null)
                {
                    errors.Add($"{label}: a lift has a family, not a group.");
                }
            }
            else
            {
                if (entry.Group is null || !Groups.Contains(entry.Group))
                {
                    errors.Add($"{label}: a movement that is not a lift needs a group among {string.Join(", ", Groups)}.");
                }

                if (entry.Family is not null)
                {
                    errors.Add($"{label}: only a lift has a family.");
                }
            }

            QuantityUnit? unit = null;
            if (entry.Unit is not null && (unit = Quantity.FromCode(entry.Unit)) is null)
            {
                errors.Add($"{label}: unknown unit '{entry.Unit}'.");
            }

            var implements = entry.Implements ?? [];
            errors.AddRange(implements.Where(i => !ImplementNames.Contains(i)).Select(i => $"{label}: unknown implement '{i}'."));
            if (implements.Contains("dumbbell") && implements.Contains("kettlebell"))
            {
                errors.Add($"{label}: a movement is a dumbbell or a kettlebell one, not both.");
            }

            if (entry.MaxRatio is { } ratio && (entry.Lift != true || ratio is <= 0 or > 1))
            {
                errors.Add($"{label}: only a lift has a 'maxRatio', above 0 and at most 1.");
            }

            // ADR 0034: what is dropped is a loaded barbell.
            if (entry.Drop == true && entry.Lift != true && !implements.Contains("barbell"))
            {
                errors.Add($"{label}: only a barbell movement has 'drop'.");
            }

            if (entry.VariantOf is { } variantOf && !Kebab().IsMatch(variantOf))
            {
                errors.Add($"{label}: 'variantOf' is a key in kebab case, such as 'overhead-press'.");
            }

            if (entry.Ladder is { } ladder && !Kebab().IsMatch(ladder))
            {
                errors.Add($"{label}: 'ladder' is a key in kebab case, such as 'push-up'.");
            }

            if ((entry.Ladder is null) != (entry.Rung is null))
            {
                errors.Add($"{label}: 'ladder' and 'rung' go together.");
            }

            if (entry.Rung is < 1)
            {
                errors.Add($"{label}: 'rung' counts from 1.");
            }

            // #305: a variant keeps the reps of the set, so every rung counts reps.
            if (entry.Ladder is not null && (entry.Lift == true || entry.Rest == true || unit is QuantityUnit.Second or QuantityUnit.Minute or QuantityUnit.Cal or QuantityUnit.CalPerHour))
            {
                errors.Add($"{label}: a rung of a ladder is neither a lift, a rest nor a movement timed or counted in calories.");
            }

            if (entry.PerSide is not (null or "arm" or "leg"))
            {
                errors.Add($"{label}: 'perSide' is 'arm' or 'leg'.");
            }

            // #995: the mark says what the reps are for, so a movement without reps has none.
            if (entry.PerSide is not null && (entry.Lift == true || entry.Rest == true || unit is QuantityUnit.Second or QuantityUnit.Minute or QuantityUnit.M or QuantityUnit.Cal or QuantityUnit.CalPerHour))
            {
                errors.Add($"{label}: only a movement counted in reps, neither a lift nor a rest, has 'perSide'.");
            }

            if (entry.Isolation == true && entry.Power == true)
            {
                errors.Add($"{label}: a movement is an isolation or a power one, not both.");
            }

            if (entry.Lift != true && (entry.SupportedBy is not null || entry.TechniqueLimited is not null))
            {
                errors.Add($"{label}: only a lift has 'supportedBy' or 'techniqueLimited'.");
            }

            if (entry.TechniqueLimited == true && (entry.SupportedBy ?? []).Count == 0)
            {
                errors.Add($"{label}: 'techniqueLimited' needs a 'supportedBy', as only a lift offered for a Renfo can be limited by technique.");
            }

            if (entry.Lift != true && (entry.Pattern is not null || entry.Contains is not null || entry.InterferesWith is not null))
            {
                errors.Add($"{label}: only a lift has a 'pattern', 'contains' or 'interferesWith'.");
            }

            if (entry.Pattern is { } pattern && !Patterns.Contains(pattern))
            {
                errors.Add($"{label}: unknown pattern '{pattern}'.");
            }

            errors.AddRange((entry.Contains ?? []).Where(c => !Patterns.Contains(c)).Select(c => $"{label}: unknown pattern '{c}' in 'contains'."));
            if (entry.Contains?.Count > 0 && entry.Pattern is null)
            {
                errors.Add($"{label}: 'contains' needs a 'pattern'.");
            }

            if (entry.Rest == true)
            {
                // #95: the rest is a line of the WOD, not a movement: no muscles, no unit, no implement.
                if (entry.Group != "rest" || entry.Muscles is not null || entry.Unit is not null || implements.Count > 0 || entry.Lift == true || entry.VariantOf is not null
                    || entry.Isolation == true || entry.Power == true)
                {
                    errors.Add($"{label}: a rest is in the 'rest' group and has no muscles, unit, implement, family of variants or mark.");
                }

                movements.Add(new SeedMovement(name, false, null, "rest", new MuscleLevels([], [], []), IsRest: true));
                continue;
            }

            if (entry.Group == "rest")
            {
                errors.Add($"{label}: only a rest is in the 'rest' group.");
            }

            var muscles = entry.Muscles;
            if (muscles is null)
            {
                errors.Add($"{label}: 'muscles' is required.");
                continue;
            }

            var levels = new[] { muscles.Principal ?? [], muscles.Secondary ?? [], muscles.Support ?? [] };
            var listed = levels.SelectMany(l => l).ToList();
            errors.AddRange(listed.Where(m => !Muscles.Contains(m)).Distinct().Select(m => $"{label}: unknown muscle '{m}'."));
            errors.AddRange(listed.GroupBy(m => m).Where(g => g.Count() > 1).Select(g => $"{label}: the muscle '{g.Key}' is listed more than once."));

            movements.Add(new SeedMovement(name, entry.Lift ?? false, entry.Family, entry.Group, new MuscleLevels(levels[0], levels[1], levels[2]), unit, implements, MaxRatio: entry.MaxRatio, Drop: entry.Drop ?? false, VariantOf: entry.VariantOf, Isolation: entry.Isolation ?? false, Power: entry.Power ?? false, SupportedBy: entry.SupportedBy, TechniqueLimited: entry.TechniqueLimited ?? false, Pattern: entry.Pattern, Contains: entry.Contains, InterferesWith: entry.InterferesWith, Ladder: entry.Ladder, Rung: entry.Rung, PerSide: entry.PerSide));
        }

        errors.AddRange(LadderProblems(movements));
        errors.AddRange(SupportProblems(movements));
        errors.AddRange(InterferenceProblems(movements));
        errors.AddRange(movements.Where(m => m.VariantOf is not null).GroupBy(m => m.VariantOf).Where(g => g.Count() == 1)
            .Select(g => $"'{g.Single().Name}': it is the only movement of the family of variants '{g.Key}'."));
        if (movements.Count == 0 && errors.Count == 0)
        {
            errors.Add("The file lists no movement.");
        }

        return errors.Count > 0 ? throw new InvalidCatalogueException("movement", errors) : new MovementCatalogue(movements);
    }

    /// <summary>#305: a ladder has at least two rungs, numbered 1 to n with none twice.</summary>
    private static IEnumerable<string> LadderProblems(List<SeedMovement> movements)
    {
        foreach (var ladder in movements.Where(m => m.Ladder is not null && m.Rung is not null).GroupBy(m => m.Ladder!))
        {
            var rungs = ladder.Select(m => m.Rung!.Value).Order().ToList();
            if (ladder.Count() < 2)
            {
                yield return $"'{ladder.Single().Name}': it is the only rung of the ladder '{ladder.Key}'.";
            }
            else if (!rungs.SequenceEqual(Enumerable.Range(1, rungs.Count)))
            {
                yield return $"The ladder '{ladder.Key}' numbers its rungs {string.Join(", ", rungs)}: they go from 1 to {rungs.Count}, each once.";
            }
        }
    }

    /// <summary>ADR 0046: a support is a movement of the file, not the lift itself, not a rest, listed once, and has no fallback mark.</summary>
    private static IEnumerable<string> SupportProblems(List<SeedMovement> movements)
    {
        var byKey = movements.GroupBy(m => Movement.KeyOf(m.Name)).ToDictionary(g => g.Key, g => g.First());
        foreach (var lift in movements.Where(m => m.SupportedBy.Count > 0))
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var support in lift.SupportedBy)
            {
                var key = Movement.KeyOf(support.Movement ?? "");
                if (support.Fallback)
                {
                    yield return $"'{lift.Name}': '{support.Movement}' has a fallback mark, which only a skill's support has.";
                }

                if (!seen.Add(key))
                {
                    yield return $"'{lift.Name}': '{support.Movement}' is listed twice.";
                }
                else if (key == Movement.KeyOf(lift.Name))
                {
                    yield return $"'{lift.Name}': it is listed as its own support.";
                }
                else if (!byKey.TryGetValue(key, out var found) || found.IsRest)
                {
                    yield return $"'{lift.Name}': unknown movement '{support.Movement}'.";
                }
            }
        }
    }

    /// <summary>ADR 0045: an explicit pair names another lift of the file, not the lift itself, once, with a known level and reason.</summary>
    private static IEnumerable<string> InterferenceProblems(List<SeedMovement> movements)
    {
        var byKey = movements.GroupBy(m => Movement.KeyOf(m.Name)).ToDictionary(g => g.Key, g => g.First());
        foreach (var movement in movements.Where(m => m.InterferesWith.Count > 0))
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pair in movement.InterferesWith)
            {
                var key = Movement.KeyOf(pair.Lift ?? "");
                if (!seen.Add(key))
                {
                    yield return $"'{movement.Name}': '{pair.Lift}' is listed twice in 'interferesWith'.";
                }
                else if (key == Movement.KeyOf(movement.Name))
                {
                    yield return $"'{movement.Name}': it is listed as interfering with itself.";
                }
                else if (!byKey.TryGetValue(key, out var found))
                {
                    yield return $"'{movement.Name}': unknown movement '{pair.Lift}' in 'interferesWith'.";
                }
                else if (!found.IsLift)
                {
                    yield return $"'{movement.Name}': '{pair.Lift}' in 'interferesWith' is not a lift.";
                }

                if (pair.Level is not ("strong" or "moderate"))
                {
                    yield return $"'{movement.Name}': the level of '{pair.Lift}' in 'interferesWith' is 'strong' or 'moderate'.";
                }

                if (pair.Reason is null || !LiftInterference.ExplicitReasons.Contains(pair.Reason))
                {
                    yield return $"'{movement.Name}': the reason of '{pair.Lift}' in 'interferesWith' is one of {string.Join(", ", LiftInterference.ExplicitReasons)}.";
                }
            }
        }
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Kebab();

    private sealed record SeedFile(List<SeedEntry>? Movements);

    private sealed record SeedEntry(string? Name, bool? Lift, string? Family, string? Group, SeedMuscles? Muscles, string? Unit = null, List<string>? Implements = null, bool? Rest = null, decimal? MaxRatio = null, bool? Drop = null, string? VariantOf = null, bool? Isolation = null, bool? Power = null, List<SkillSupport>? SupportedBy = null, bool? TechniqueLimited = null, string? Pattern = null, List<string>? Contains = null, List<ExplicitInterference>? InterferesWith = null, string? Ladder = null, int? Rung = null, string? PerSide = null);

    private sealed record SeedMuscles(List<string>? Principal, List<string>? Secondary, List<string>? Support);
}

/// <summary>The seed file breaks a rule of the data model; the application and <c>migrate</c> refuse to start.</summary>
public sealed class InvalidCatalogueException(string catalogue, IReadOnlyList<string> errors)
    : Exception($"The {catalogue} catalogue is invalid:" + Environment.NewLine + string.Join(Environment.NewLine, errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
