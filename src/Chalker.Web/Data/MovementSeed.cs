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
    /// Inserts every seeded movement whose name key is absent. Never updates or deletes (ADR 0007),
    /// so redeploying neither duplicates nor removes entries. Returns the number inserted.
    /// </summary>
    public static async Task<int> Apply(ChalkerDbContext db, MovementCatalogue catalogue, DateTimeOffset now)
    {
        var present = (await db.Movements.Select(m => m.NameKey).ToListAsync()).ToHashSet(StringComparer.Ordinal);
        var missing = catalogue.All.Where(m => !present.Contains(Movement.KeyOf(m.Name))).ToList();
        db.Movements.AddRange(missing.Select(m => Movement.Seeded(m.Name, m.IsLift, now)));
        await db.SaveChangesAsync();
        return missing.Count;
    }
}
