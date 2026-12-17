using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Data;

internal static class PlannedLiftQueries
{
    /// <summary>The names of the lifts a Renfo was planned for (ADR 0046), in the order kept; an id no longer known is left out.</summary>
    public static async Task<IReadOnlyList<string>> PlannedLiftNames(this ChalkerDbContext db, IReadOnlyList<Guid> ids)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var names = await db.Movements.AsNoTracking().Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.Name);
        return [.. ids.Where(names.ContainsKey).Select(id => names[id])];
    }
}
