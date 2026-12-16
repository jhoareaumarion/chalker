using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// Keeps the records of a done session in step with its Force sets (#545, ADR 0045), in the transaction that saves
/// the session: the caller saves right after.
/// </summary>
internal static class PrRecorder
{
    private const string Key = "PrsRecorded";

    /// <summary>Removes the records that no set supports any more and adds those of the sets heavier than the PR; the records added.</summary>
    public static async Task<IReadOnlyList<RepMaxRecord>> Apply(ChalkerDbContext db, Session session, DateTimeOffset now)
    {
        if (session.IsPlanned)
        {
            return [];
        }

        var lifts = session.Parts.OfType<StrengthPart>().SelectMany(p => p.Sets).Select(s => s.MovementId).Distinct().ToList();
        var records = await db.RepMaxRecords.Where(r => lifts.Contains(r.MovementId) || r.SessionId == session.Id).ToListAsync();
        var outcome = AutomaticPrs.Apply(session, records, now);
        db.RepMaxRecords.RemoveRange(outcome.Removed);
        db.RepMaxRecords.AddRange(outcome.Added);
        return outcome.Added;
    }

    /// <summary>Keeps the ids for the page the athlete lands on after the save.</summary>
    public static void Tell(ITempDataDictionary tempData, IReadOnlyList<RepMaxRecord> added)
    {
        if (added.Count > 0)
        {
            // A prefix: the cookie provider turns a string that is a single guid into a Guid.
            tempData[Key] = "ids:" + string.Join(',', added.Select(r => r.Id));
        }
    }

    /// <summary>The ids told by <see cref="Tell"/>, once.</summary>
    public static IReadOnlyList<Guid> Told(ITempDataDictionary tempData) =>
        tempData[Key] is string ids && ids.StartsWith("ids:", StringComparison.Ordinal) ? [.. ids["ids:".Length..].Split(',').Select(Guid.Parse)] : [];
}
