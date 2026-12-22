using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// Keeps the records of a done session in step with its Force sets and the sets of its Renfo (#545, #873, ADR 0045, ADR 0060), in the transaction that saves
/// the session: the caller saves right after.
/// </summary>
internal static class PrRecorder
{
    private const string Key = "PrsRecorded";

    private const string TryKey = "PrsToTry";

    private const string QueuedKey = "PrsRecordedQueued";

    /// <summary>Removes the records that no set supports any more and adds those of the sets heavier than the PR; the records added.</summary>
    public static async Task<IReadOnlyList<RepMaxRecord>> Apply(ChalkerDbContext db, Session session, DateTimeOffset now)
    {
        if (session.IsPlanned)
        {
            return [];
        }

        var movements = session.Parts.OfType<StrengthPart>().SelectMany(p => p.Sets).Select(s => s.MovementId)
            .Concat(session.Parts.OfType<AccessoryPart>().SelectMany(p => p.Movements).Select(m => m.MovementId)).Distinct().ToList();
        var lifts = (await db.Movements.Where(m => m.IsLift && movements.Contains(m.Id)).Select(m => m.Id).ToListAsync()).ToHashSet();
        var records = await db.RepMaxRecords.Where(r => movements.Contains(r.MovementId) || r.SessionId == session.Id).ToListAsync();
        var outcome = AutomaticPrs.Apply(session, records, now, lifts);
        db.RepMaxRecords.RemoveRange(outcome.Removed);
        db.RepMaxRecords.AddRange(outcome.Added);
        return outcome.Added;
    }

    /// <summary>
    /// Keeps the ids for the page the athlete lands on after the save, and whether the save waited in the outbox: a
    /// session validated offline gives no ratio to the weight when it is sent (#890, ADR 0059).
    /// </summary>
    public static void Tell(ITempDataDictionary tempData, IReadOnlyList<RepMaxRecord> added, HttpRequest request)
    {
        if (added.Count > 0)
        {
            // A prefix: the cookie provider turns a string that is a single guid into a Guid.
            tempData[Key] = "ids:" + string.Join(',', added.Select(r => r.Id));
            if (request.Headers.ContainsKey(AppliedOnce.Queued))
            {
                tempData[QueuedKey] = "queued";
            }
        }
    }

    /// <summary>The save told by <see cref="Tell"/> waited in the outbox; read once, with the ids.</summary>
    public static bool ToldQueued(ITempDataDictionary tempData) => tempData[QueuedKey] is "queued";

    /// <summary>The ids told by <see cref="Tell"/>, once.</summary>
    public static IReadOnlyList<Guid> Told(ITempDataDictionary tempData) =>
        tempData[Key] is string ids && ids.StartsWith("ids:", StringComparison.Ordinal) ? [.. ids["ids:".Length..].Split(',').Select(Guid.Parse)] : [];

    /// <summary>
    /// Asks the page after the save to say which lifts a WOD set of the session raised a PR to attempt for (#875, ADR 0060).
    /// Nothing for a plan, a session without a WOD part, or a save that waited in the outbox: it is not seen then.
    /// </summary>
    public static void TellToTry(ITempDataDictionary tempData, HttpRequest request, Session session)
    {
        if (!session.IsPlanned && !request.Headers.ContainsKey(AppliedOnce.Queued) && session.Parts.Any(p => p is AmrapPart or ForTimePart or EmomPart))
        {
            tempData[TryKey] = "session:" + session.Id;
        }
    }

    /// <summary>The session told by <see cref="TellToTry"/>, once.</summary>
    public static Guid? ToTry(ITempDataDictionary tempData) =>
        tempData[TryKey] is string told && told.StartsWith("session:", StringComparison.Ordinal) ? Guid.Parse(told["session:".Length..]) : null;
}
