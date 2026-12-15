using Chalker.Domain;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Data;

/// <summary>The embedded <c>seed/movements.json</c>, and the <c>migrate</c> step that copies its names to the database.</summary>
internal static class MovementSeed
{
    /// <summary>Reads and validates the embedded seed file; throws <see cref="InvalidCatalogueException"/> when it breaks a rule.</summary>
    public static MovementCatalogue LoadCatalogue()
    {
        using var stream = typeof(MovementSeed).Assembly.GetManifestResourceStream("seed/movements.json")
            ?? throw new InvalidOperationException("seed/movements.json is not embedded in the build.");
        using var reader = new StreamReader(stream);
        return MovementCatalogue.Parse(reader.ReadToEnd());
    }

    /// <summary>
    /// Inserts every seeded movement whose name key is absent, and marks as completed every movement an athlete added
    /// that the seed now holds with the same lift flag (#429, ADR 0040). Never deletes, and changes nothing else
    /// (ADR 0007), so redeploying neither duplicates nor removes entries. A movement whose lift flag differs from
    /// the seed's is left as it is and named in the result, for the operator.
    /// </summary>
    public static async Task<SeedResult> Apply(ChalkerDbContext db, MovementCatalogue catalogue, DateTimeOffset now)
    {
        var existing = await db.Movements.ToListAsync();
        var present = existing.Select(m => m.NameKey).ToHashSet(StringComparer.Ordinal);
        var missing = catalogue.All.Where(m => !present.Contains(Movement.KeyOf(m.Name))).ToList();
        db.Movements.AddRange(missing.Select(m => Movement.Seeded(m.Name, m.IsLift, now)));

        var completed = 0;
        var mismatched = new List<string>();
        foreach (var movement in existing.Where(m => !m.IsSeeded))
        {
            if (catalogue.Find(movement.NameKey) is not { } seed)
            {
                continue;
            }

            if (seed.IsLift != movement.IsLift)
            {
                mismatched.Add(movement.Name);
                continue;
            }

            movement.Complete(now);
            completed++;
        }

        await db.SaveChangesAsync();
        return new SeedResult(missing.Count, completed, mismatched);
    }
}

/// <summary>What <see cref="MovementSeed.Apply"/> did: movements inserted, movements athletes added that it completed, and those it left because their lift flag differs from the seed's.</summary>
internal sealed record SeedResult(int Inserted, int Completed, IReadOnlyList<string> Mismatched);
