using Chalker.Domain;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>The duration of a session under its rating, and the one of the watch beside it: <see cref="DurationCard"/>.</summary>
internal sealed class DurationCards : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No duration", null, null, null);
        yield return Of("The watch gives it", null, null, 3120);
        yield return Of("Typed, without a watch", 3600, DurationSource.Typed, null);
        yield return Of("Typed, and the watch differs", 3600, DurationSource.Typed, 3120);
        yield return Of("Typed, and the watch gives the same minutes", 3600, DurationSource.Typed, 3629);
        yield return Of("Typed, and the watch gives half a minute more", 3600, DurationSource.Typed, 3630);
        yield return Of("Typed, and the watch gives nothing", 3600, DurationSource.Typed, 0);
        yield return Of("Typed, and the watch gives less than half a minute", 3600, DurationSource.Typed, 29);
        yield return Of("Of the run, and the watch counts", 3600, DurationSource.Run, 3120);
        yield return Of("Of the run, without a watch", 3600, DurationSource.Run, null);
        yield return Of("Of the run, and the watch gives nothing", 3600, DurationSource.Run, 0);
    }

    private static Case Of(string name, int? sessionSeconds, DurationSource? source, int? watchSeconds) => new(name, new { sessionSeconds, source, watchSeconds }, () =>
    {
        var card = new DurationCard(SessionLoad.Counted(sessionSeconds, source, watchSeconds), watchSeconds, null, "watch");
        return new { card.Minutes, card.OfferedMinutes, namesWatch = card.Source is not null };
    });
}
