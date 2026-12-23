using Chalker.Domain;
using Chalker.Web.Pages.Profile;

namespace Chalker.Comparison.Subjects;

/// <summary>The weights newest first, and the typed ones that the forms change: <see cref="WeightsModel"/>.</summary>
internal sealed class WeightLists : Subject
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 7, 30, 0, TimeSpan.FromHours(1));

    protected override IEnumerable<Case> Cases()
    {
        var deleted = Received("Deleted", Now);
        deleted.Forget(Now);
        yield return Of("No weight", []);
        yield return Of("By day, then by time, one without a time as the earliest", [Received("Morning", Now.AddDays(-1)), Typed("Without a time", -1), Received("Evening", Now.AddDays(-1).AddHours(12)), Typed("Today", 0), Received("Before", Now.AddDays(-2)), deleted]);
        foreach (var (name, first, second) in new[] { ("one order", "Weight A", "Weight B"), ("the other order", "Weight B", "Weight A") })
        {
            yield return Of($"Of the same time, in {name}", [Received(first, Now), Received(second, Now)]);
        }
    }

    private static BodyWeight Typed(string name, int days) => MadeUp.WithId(BodyWeight.Typed(new(74.5m, new DateOnly(2026, 12, 20).AddDays(days)), Now), name);

    private static BodyWeight Received(string name, DateTimeOffset at) => MadeUp.WithId(BodyWeight.Receive(new(at, 74.52m, null, null), Now), name);

    private static Case Of(string name, BodyWeight[] weights) => new(name, new { weights }, () => new
    {
        newestFirst = WeightsModel.NewestFirst(weights.AsQueryable()).Select(w => w.Id),
        typed = WeightsModel.Typed(weights.AsQueryable()).Select(w => w.Id),
    });
}
