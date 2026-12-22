using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Prs;

/// <summary>
/// One lift of the line after a save (#875, ADR 0060): its name and
/// pictogram, its rep counts to attempt and the set the newest of them comes from.
/// </summary>
internal sealed record PrTryLine(Guid LiftId, string Name, string? PictogramSlug, IReadOnlyList<PrToAttempt> Attempts)
{
    /// <summary>The set the line says it comes from: the newest of its rep counts.</summary>
    public PrSourceSet Source => Attempts.OrderByDescending(a => a.Source.On).First().Source;

    /// <summary>The rep count most worth a session, the one the tile « Force » of the home page shows for the lift (ADR 0064).</summary>
    public PrToAttempt Best => new LiftPrsToAttempt(LiftId, Attempts).Best;

    /// <summary>The lines of <paramref name="lifts"/>, in their order.</summary>
    public static async Task<IReadOnlyList<PrTryLine>> Of(ChalkerDbContext db, MovementCatalogue catalogue, IEnumerable<LiftPrsToAttempt> lifts)
    {
        var shown = lifts.ToList();
        var ids = shown.Select(l => l.LiftId).ToList();
        var movements = await db.Movements.AsNoTracking().Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id);
        return [.. shown.Select(l =>
        {
            var lift = movements[l.LiftId];
            var seeded = lift.IsSeeded ? catalogue.Find(lift.NameKey) : null;
            return new PrTryLine(lift.Id, lift.Name, seeded is null ? null : BodyMap.BodyMapMarkup.Slug(seeded.Name), l.Attempts);
        })];
    }
}
