using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Data.Sharing;

/// <summary>
/// The one count across athletes <c>migrate</c> logs (ADR 0007): achievements whose skill is no longer in the tree.
/// It returns a number only.
/// </summary>
internal static class UnknownSkillAchievements
{
    public static Task<int> Count(ChalkerDbContext db, IReadOnlyCollection<string> knownKeys) =>
        db.SkillAchievements.IgnoreQueryFilters().CountAsync(a => !knownKeys.Contains(a.SkillKey));
}
