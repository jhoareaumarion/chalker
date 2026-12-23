using System.Reflection;
using Chalker.Domain;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>Which parts of a session are attempts, and what each changes: <c>IndexModel.Modifications</c>.</summary>
internal sealed class SessionModifications : Subject
{
    private static readonly MethodInfo Modifications =
        typeof(IndexModel).GetMethod("Modifications", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("IndexModel.Modifications is gone.");

    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, session) in MadeUp.Sessions())
        {
            yield return Of($"Session: {name}", session);
        }

        (string, string)[] load = [("kg", "43")];
        var fran = MadeUp.ForTime("12", "5:00",
            MadeUp.Line("Thruster", "21", load) with { MoreSets = [MadeUp.Set("15", load), MadeUp.Set("9", load)] },
            MadeUp.Line("Pull-up", "21") with { MoreSets = [MadeUp.Set("15"), MadeUp.Set("9")] });
        var at = new DateTime(2026, 12, 5, 18, 30, 0);
        var shorter = fran with { CapMinutes = "10" };
        yield return Of("A Fran done as asked and a modified one beside a part that is not an attempt",
            Marked(MadeUp.Session(at, fran, shorter, MadeUp.FreeForm("Footing")), "fran", 0, 1));
        yield return Of("A Fran against the other column", Marked(MadeUp.Session(at, fran), "fran", 0), Sex.Women);
        yield return Of("A Fran while no column is chosen", Marked(MadeUp.Session(at, fran), "fran", 0), null);
        yield return Of("A key that the catalogue no longer has", Changed(Marked(MadeUp.Session(at, fran), "fran", 0), "BenchmarkKey", "gone"));
        yield return Of("A version that is missing", Changed(Marked(MadeUp.Session(at, fran), "fran", 0), "BenchmarkVersion", null));
        yield return Of("A part that no longer fits its benchmark", Changed(Marked(MadeUp.Session(at, fran), "fran", 0), "BenchmarkKey", "cindy"));

        var plan = MadeUp.Plan(at.AddDays(20), fran with { Outcome = null, TimeMinutes = null, TimeSeconds = null });
        Set(plan.Parts[0], "BenchmarkKey", "fran");
        Set(plan.Parts[0], "BenchmarkVersion", BenchmarkLevel.Rx);
        yield return Of("A plan has none", plan);
    }

    private static Session Marked(Session session, string key, params int[] positions)
    {
        foreach (var position in positions)
        {
            if (!session.MarkPart(position, MadeUp.Benchmarks.Find(key), BenchmarkLevel.Rx, MadeUp.Created))
            {
                throw new InvalidOperationException($"The part is not a {key}.");
            }
        }

        return session;
    }

    /// <summary>A part as the database could hold it after the catalogue changed.</summary>
    private static Session Changed(Session session, string property, object? value)
    {
        Set(session.Parts[0], property, value);
        return session;
    }

    private static void Set(SessionPart part, string property, object? value) =>
        typeof(SessionPart).GetProperty(property)!.SetValue(part, value);

    private static Case Of(string name, Session session, Sex? loads = Sex.Men) =>
        // As the sessions list asks: a plan has no difference.
        new(name, new { session, loads }, () => session.IsPlanned
            ? new Dictionary<Guid, IReadOnlyList<PrescriptionDifference>>()
            : Modifications.Invoke(null, [MadeUp.Benchmarks, session.Parts.OrderBy(p => p.Position), loads]));
}
