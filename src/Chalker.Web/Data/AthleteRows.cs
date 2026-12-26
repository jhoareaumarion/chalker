using System.Reflection;
using Chalker.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Chalker.Web.Data;

/// <summary>
/// Everything that the database holds of an athlete besides their own row: what the reset (#554) and the deletion after a
/// switch (#1141) delete. The context acts for that athlete, and the caller holds their row in a transaction.
/// </summary>
internal static class AthleteRows
{
    /// <summary>The one table whose rows stay, without the athlete: the catalogue is shared.</summary>
    public const string Unlinked = "movements";

    /// <summary>
    /// Deletes their rows. The ownership filter already limits each delete to the athlete; the condition says it again. A
    /// new table of theirs is added here: a test, and the deletion itself, count what is left in every table.
    /// </summary>
    public static async Task Delete(ChalkerDbContext db, Guid athlete, CancellationToken cancellation)
    {
        // A session takes its parts, sets, lines, quantities, planned sets and the records it confirmed.
        await db.RepMaxRecords.Where(r => r.AthleteId == athlete).ExecuteDeleteAsync(cancellation);
        await db.PrAttemptDismissals.Where(d => d.AthleteId == athlete).ExecuteDeleteAsync(cancellation);
        // Before the sessions they are linked to, which would only unlink them.
        await db.Workouts.Where(w => w.AthleteId == athlete).ExecuteDeleteAsync(cancellation);
        await db.Nights.Where(n => n.AthleteId == athlete).ExecuteDeleteAsync(cancellation);
        await db.Sessions.Where(s => s.AthleteId == athlete).ExecuteDeleteAsync(cancellation);
        await db.SkillAchievements.Where(a => a.AthleteId == athlete).ExecuteDeleteAsync(cancellation);
        await db.BodyWeights.Where(w => w.AthleteId == athlete).ExecuteDeleteAsync(cancellation);
        await db.WearableRecords.Where(r => r.AthleteId == athlete).ExecuteDeleteAsync(cancellation);
        await db.PushSubscriptions.Where(s => s.AthleteId == athlete).ExecuteDeleteAsync(cancellation);
        await db.AppliedOperations.Where(o => o.AthleteId == athlete).ExecuteDeleteAsync(cancellation);
        // Their sign-ins on every device: each holds what Keycloak said of them.
        await db.AuthSessions.Where(s => s.AthleteId == athlete).ExecuteDeleteAsync(cancellation);
        // The movements they added stay in the shared catalogue, without an author.
        await db.Movements.Where(m => m.CreatedByAthleteId == athlete)
            .ExecuteUpdateAsync(set => set.SetProperty(m => m.CreatedByAthleteId, (Guid?)null), cancellation);
    }

    /// <summary>
    /// How many rows of each table refer to the athlete, in the order of the names. The tables come from the model, not from
    /// the list above: one that is forgotten there is counted here.
    /// </summary>
    public static async Task<IReadOnlyList<(string Table, int Rows)>> Count(ChalkerDbContext db, Guid athlete, CancellationToken cancellation)
    {
        var counts = new List<(string, int)>();
        foreach (var (entity, key) in Tables(db.Model))
        {
            var count = typeof(AthleteRows).GetMethod(nameof(CountOf), BindingFlags.NonPublic | BindingFlags.Static)!.MakeGenericMethod(entity.ClrType);
            counts.Add((entity.GetTableName()!, await (Task<int>)count.Invoke(null, [db, key, athlete, cancellation])!));
        }

        return counts;
    }

    /// <summary>Every table that refers to an athlete, with the property that does.</summary>
    public static IEnumerable<(IEntityType Entity, string Key)> Tables(IModel model) =>
        model.GetEntityTypes()
            .SelectMany(e => e.GetDeclaredForeignKeys().Where(k => k.PrincipalEntityType.ClrType == typeof(Athlete)).Select(k => (Entity: e, Key: k.Properties.Single().Name)))
            .OrderBy(t => t.Entity.GetTableName(), StringComparer.Ordinal);

    private static Task<int> CountOf<T>(ChalkerDbContext db, string key, Guid athlete, CancellationToken cancellation)
        where T : class =>
        db.Set<T>().CountAsync(row => EF.Property<Guid?>(row, key) == athlete, cancellation);
}
