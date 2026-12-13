using Chalker.Domain;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Data;

internal static class SkillProgressQueries
{
    /// <summary>Where the signed-in athlete stands on the tree.</summary>
    public static async Task<SkillProgress> SkillProgress(this ChalkerDbContext db, SkillCatalogue catalogue) =>
        catalogue.Progress(await db.SkillAchievements.ToDictionaryAsync(a => a.SkillKey, a => a.Level));
}
