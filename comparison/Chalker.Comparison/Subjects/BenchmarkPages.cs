using Chalker.Domain;
using Chalker.Web.FigurePictograms;
using Chalker.Web.Pages.Sessions;
using Microsoft.Extensions.Localization;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// A benchmark as its pages say it (<see cref="BenchmarkText"/>), and a version as the steps of a new session start with it:
/// what <c>FilledFormModel</c> does, a plan of the part then <see cref="Web.Pages.Sessions.SessionSteps"/>.
/// </summary>
internal sealed class BenchmarkPages : Subject
{
    private static readonly DateTime At = new(2026, 12, 10, 18, 30, 0);

    private static readonly MovementChoices Choices = new(MadeUp.AllMovements, MadeUp.Movements);

    protected override IEnumerable<Case> Cases()
    {
        var texts = SessionTextData.Texts<Web.Resources.Sessions>();
        foreach (var benchmark in MadeUp.Benchmarks.All)
        {
            foreach (var version in benchmark.Versions)
            {
                foreach (var loads in new Sex?[] { null, Sex.Men, Sex.Women })
                {
                    yield return new($"Said: {benchmark.Key}, {version.Level}, {loads?.ToString() ?? "no loads"}", new { benchmark = benchmark.Key, level = version.Level, loads }, () => new
                    {
                        lines = BenchmarkText.Lines(version, loads),
                        summary = BenchmarkText.Summary(benchmark, version, loads, texts),
                    });
                }

                foreach (var loads in Enum.GetValues<Sex>())
                {
                    var used = Choices.All.Where(m => version.Lines.Any(l => l.Movement == m.Name))
                        .Select(m => new { m.Id, m.Name, m.DefaultUnit, m.Implements, m.IsRest, figure = FigurePictogram.SymbolOf(m.Name) });
                    yield return new($"Started: {benchmark.Key}, {version.Level}, {loads}", new { benchmark = benchmark.Key, level = version.Level, loads, choices = used }, () => Steps(benchmark, version, loads));
                }
            }
        }

        // Lines that no benchmark of the seed has: the same several sets without reps, and two schemes.
        var odd = new BenchmarkVersion(BenchmarkLevel.Rx, null, null, null, null, null,
        [
            new("Run", [null, null], null, [(QuantityUnit.M, 400m)]),
            new("Thruster", [21, 15], new(43m, 29m), []),
            new("Pull-up", [21, 15], null, []),
            new("Burpee", [10], null, []),
            new("Sit-up", [12, 9], null, []),
            new("Row erg", [null], null, [(QuantityUnit.M, 1000m)]),
        ]);
        yield return new("Said: lines with and without a scheme", new { version = new { lines = odd.Lines.Select(l => new { l.Movement, l.Reps, l.Load, quantities = l.Quantities.Select(q => new { q.Unit, q.Value }) }) } }, () => new { lines = BenchmarkText.Lines(odd, Sex.Men) });
    }

    private static object? Steps(Benchmark benchmark, BenchmarkVersion version, Sex loads)
    {
        var form = PartForm.ForBenchmark(benchmark, version, loads, Choices);
        var (input, _) = SessionInput.Validate(At.AddDays(1), null, [form.ToFields(Choices)], At, planned: true, canPlan: true, MadeUp.Benchmarks);
        var session = Session.Create(input!, MadeUp.Created);
        // The fields that the form of the site posts are left out: the app keeps the part.
        return Web.Pages.Sessions.SessionSteps.Of(session, Choices, _ => ("", false), _ => $"{benchmark.Name} · {version.Level}")?.Select(part => part with { Fields = [] });
    }
}
