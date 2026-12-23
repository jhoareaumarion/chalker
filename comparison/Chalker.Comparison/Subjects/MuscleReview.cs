using Chalker.Domain;
using Review = Chalker.Web.Pages.Muscles.MuscleReview;

namespace Chalker.Comparison.Subjects;

/// <summary>What the muscle review of the site says of its volume and fatigue: <see cref="Review"/>. Loading it needs the database: the app has unit tests for it.</summary>
internal sealed class MuscleReview : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("No done session", false, 0, [], []);
        yield return Of("Without a done session there is no priority, whatever the volume", false, 0, new() { ["quads"] = 5 }, []);
        yield return Of("A first session", true, 7, new() { ["quads"] = 10, ["glutes"] = 6.5m }, new() { ["quads"] = 10, ["hamstrings"] = 6 });
        yield return Of("A history of 20 days", true, 20, [], []);
        yield return Of("A history of 21 days", true, 21, [], []);
        yield return Of("Nothing to strengthen", true, 21, MovementCatalogue.Muscles.ToDictionary(m => m, _ => 12m), []);
    }

    private static Case Of(string name, bool hasSessions, int historyDays, Dictionary<string, decimal> volume, Dictionary<string, decimal> fatigue)
    {
        var review = new Review(hasSessions, historyDays, volume, fatigue, new Dictionary<string, IReadOnlyList<Review.WorkedSession>>());
        return new(name, new { review = new { review.HasSessions, review.HistoryDays, review.Volume, review.Fatigue, review.Worked }, muscles = MovementCatalogue.Muscles },
            () => new { review.Provisional, review.Priority });
    }
}
