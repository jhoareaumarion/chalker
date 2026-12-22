using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The card « Durée de la séance » (#906, ADR 0061 section 3): the duration that counts and where it comes from, and the
/// watch's own value when the athlete typed another.
/// </summary>
/// <param name="Counted">The duration that counts; null when the session has none.</param>
/// <param name="WatchSeconds">The duration of the linked workout; null when none is linked.</param>
/// <param name="ChangeUrl">The page of the wheel; null where a button of the page opens it (the run).</param>
/// <param name="Watch">The source line of the linked workout; null when none is linked.</param>
internal sealed record DurationCard(CountedDuration? Counted, int? WatchSeconds, string? ChangeUrl, string? Watch = null)
{
    /// <summary>The watch named under the page's title, when the duration shown or offered is its own (ADR 0062 section 6).</summary>
    public string? Source => Counted?.Origin == DurationOrigin.Watch || OfferedMinutes is not null ? Watch : null;

    /// <summary>The whole minutes that count, as the load multiplies them.</summary>
    public int? Minutes => SessionLoad.Minutes(Counted?.Seconds);

    /// <summary>
    /// The watch's minutes, offered under a typed duration that differs from them: « Prendre 52 min ». The watch's value
    /// is offered, never imposed (#906).
    /// </summary>
    public int? OfferedMinutes => Counted?.Origin == DurationOrigin.Typed && SessionLoad.Minutes(WatchSeconds) is { } watch && watch != Minutes ? watch : null;

    public static async Task<DurationCard> Of(ChalkerDbContext db, Session session, string? changeUrl)
    {
        var watch = (await db.LinkedWorkouts([session.Id])).GetValueOrDefault(session.Id);
        return new(SessionLoad.Counted(session.DurationSeconds, session.DurationSource, watch?.DurationSeconds), watch?.DurationSeconds, changeUrl, watch is null ? null : ConnectedWatches.Source(watch.Provider, watch.Device));
    }
}
