using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Chalker.Domain;

/// <summary>A part of a place with its own equipment and limits (ADR 0034).</summary>
public sealed record TrainingArea(string Key, string Name, IReadOnlyList<string> Implements, decimal? MaxBarbellKg = null, bool NoDrop = false)
{
    /// <summary>
    /// Whether the movement can be done here with this barbell load: everything it needs is here, a lift needing the
    /// barbell; it is not dropped where dropping is forbidden; the bar is not over the maximum. A movement with no
    /// proposed load passes the maximum.
    /// </summary>
    public bool Allows(SeedMovement movement, decimal? barbellKg = null)
    {
        var needed = movement.Implements ?? [];
        var usesBar = movement.IsLift || needed.Contains("barbell");
        return needed.All(Implements.Contains)
            && (!movement.IsLift || Implements.Contains("barbell"))
            && !(NoDrop && movement.Drop)
            && !(usesBar && barbellKg > MaxBarbellKg);
    }
}

/// <summary>Where one trains, with one area or more.</summary>
public sealed record TrainingPlace(string Key, string Name, IReadOnlyList<TrainingArea> Areas);

/// <summary>The training places, loaded from <c>seed/places.json</c> at startup and held in memory (ADR 0034).</summary>
public sealed partial class PlaceCatalogue
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Disallow,
    };

    private PlaceCatalogue(IReadOnlyList<TrainingPlace> places) => All = places;

    public IReadOnlyList<TrainingPlace> All { get; }

    /// <summary>The area with this key, if any: an unknown key counts as none.</summary>
    public TrainingArea? FindArea(string? key) => All.SelectMany(p => p.Areas).FirstOrDefault(a => a.Key == key);

    /// <summary>Reads and validates the seed file. Throws <see cref="InvalidCatalogueException"/> listing every problem.</summary>
    public static PlaceCatalogue Parse(string json)
    {
        SeedFile? file;
        try
        {
            file = JsonSerializer.Deserialize<SeedFile>(json, Json);
        }
        catch (JsonException e)
        {
            throw new InvalidCatalogueException("place", [$"The file is not valid: {e.Message}"]);
        }

        var errors = new List<string>();
        var places = new List<TrainingPlace>();
        var placeKeys = new HashSet<string>(StringComparer.Ordinal);
        var areaKeys = new HashSet<string>(StringComparer.Ordinal);

        void Check(string? key, string? name, HashSet<string> taken)
        {
            if (key is null || !Slug().IsMatch(key))
            {
                errors.Add($"'{key}': a key is a lower-case slug.");
            }
            else if (!taken.Add(key))
            {
                errors.Add($"'{key}': the key is listed twice.");
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                errors.Add($"'{key}': 'name' is required.");
            }
        }

        foreach (var place in file?.Places ?? [])
        {
            Check(place.Key, place.Name, placeKeys);
            var areas = new List<TrainingArea>();
            foreach (var area in place.Areas ?? [])
            {
                Check(area.Key, area.Name, areaKeys);
                var implements = area.Implements ?? [];
                errors.AddRange(implements.Where(i => !MovementCatalogue.ImplementNames.Contains(i)).Select(i => $"'{area.Key}': unknown implement '{i}'."));
                if (area.MaxBarbellKg <= 0)
                {
                    errors.Add($"'{area.Key}': 'maxBarbellKg' is above 0.");
                }

                areas.Add(new TrainingArea(area.Key ?? "", area.Name ?? "", implements, area.MaxBarbellKg, area.NoDrop ?? false));
            }

            if (areas.Count == 0)
            {
                errors.Add($"'{place.Key}': a place has at least one area.");
            }

            places.Add(new TrainingPlace(place.Key ?? "", place.Name ?? "", areas));
        }

        if (places.Count == 0)
        {
            errors.Add("The file lists no place.");
        }

        return errors.Count > 0 ? throw new InvalidCatalogueException("place", errors) : new PlaceCatalogue(places);
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Slug();

    private sealed record SeedFile(List<SeedPlace>? Places);

    private sealed record SeedPlace(string? Key, string? Name, List<SeedArea>? Areas);

    private sealed record SeedArea(string? Key, string? Name, List<string>? Implements, decimal? MaxBarbellKg = null, bool? NoDrop = null);
}
