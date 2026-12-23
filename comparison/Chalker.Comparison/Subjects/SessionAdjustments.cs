using Chalker.Domain;
using static Chalker.Comparison.MadeUp;

namespace Chalker.Comparison.Subjects;

/// <summary>A plan lightened, or replaced by an active recovery: <see cref="SessionAdjustment"/>.</summary>
internal sealed class SessionAdjustments : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return new("Constants", new { rule = "constants" }, () => new
        {
            share = SessionAdjustment.Share,
            minutes = SessionAdjustment.RecoveryMinutes,
            step = SessionAdjustment.LoadStepKg,
            seconds = SessionAdjustment.DurationStepSeconds,
        });

        // By a quarter of a kilo, with loads that end exactly on a step; then loads just beside one.
        decimal[] loads = [.. Enumerable.Range(1, 240).Select(i => i * 0.25m), 99.99m, 100m, 100.01m, 102.5m, 133.33m, 133.34m, 500m];
        yield return new("Loads", new { rule = "loads", loads }, () => loads.Select(kg => new[]
        {
            SessionAdjustment.Plates(kg), SessionAdjustment.Standard(kg, Standards.DumbbellKg), SessionAdjustment.Standard(kg, Standards.KettlebellKg),
        }));
        yield return new("Counts and durations", new { rule = "counts", most = 60, seconds = 1300, longest = 20000 }, () => new
        {
            fewer = Enumerable.Range(0, 61).Select(SessionAdjustment.Fewer),
            large = SessionAdjustment.Fewer(999),
            minutes = Enumerable.Range(0, 1301).Where(s => s % 10 is 0 or 1 or 9).Select(SessionAdjustment.Minutes),
            longest = SessionAdjustment.Minutes(20000),
        });

        // The site only adjusts a plan; the rule reads any session.
        foreach (var (name, session) in Sessions())
        {
            yield return new(name, new { rule = "readyMade", session = name }, () =>
            {
                var (lightened, changes) = Lightened(session, wodOnly: false);
                return new { lightened.Parts, changes };
            });
        }

        var at = new DateTime(2026, 12, 25, 18, 30, 0);
        var row = Line("KB Row", "10", ("kg", "24"));
        yield return Lighten("Standard bells, in pairs or not, and a movement of an athlete", Plan(at, Renfo("3", row, Line("Bicep curl", "12", ("kg", "10")), Line("DB Row", "12", ("kg", "20")) with { MoreSets = [Set("12", ("kg", "20")), Set("10", ("kg", "21"))] },
            Line("Zercher carry", null, ("kg", "40"), ("m", "40")), Line("Kip swing", "8", ("kg", "10")), Line("Ring row", "10"))));
        yield return Lighten("The WOD only", Plan(at, Force("Back squat", ("5", "60")), Renfo("3", row), Amrap("12", null, null, Line("Pull-up", "10"))), wodOnly: true);
        yield return Lighten("A warm-up is kept", Plan(at, Renfo("2", row) with { Warmup = true }, Renfo("2", row)));
        yield return Lighten("The same change twice in a part, and in two parts", Plan(at, Renfo("2", row, row), Renfo("2", row)));
        yield return Lighten("The same load and the same lift, once each", Plan(at, Force("Back squat", ("5", "60"), ("3", "60"), ("1", "61"), ("1", "2,5"), ("1", "1"))));
        yield return Lighten("A For Time of one round: its reps, a line without", Plan(at, ForTime(null, null, Line("Wall ball", "21", ("kg", "9")) with { MoreSets = [Set("15", ("kg", "9")), Set("1", ("kg", "9"))] }, Line("Run", null, ("m", "400")), Line("Burpee", "1"), Line("Push-up", "21"))));
        yield return Lighten("A For Time in rounds, its cap of a minute", Plan(at, ForTime("1", null, Line("Burpee", "10")) with { Times = "5" }));
        yield return Lighten("A For Time done several times", Repeated(Plan(at, ForTime("15", null, Line("Burpee", "10")), ForTime(null, null, Line("Burpee", "10"))), 2, 5));
        yield return Lighten("A For Time in blocks, two of the same rounds", Plan(at, ForTime("15", null, Line("Burpee", "10") with { Block = 0 }, Line("Push-up", "10") with { Block = 1 }, Line("Pull-up", "5") with { Block = 2 }) with { BlockRounds = ["5", "5", "1"] }));
        yield return Lighten("An EMOM of one interval, an AMRAP of a minute: nothing changes", Attempt(Plan(at, Emom("60", "1", null, Line("Burpee", "5")), Amrap("1", null, null, Line("Burpee", "5"))), 1));
        yield return Lighten("Attempts of benchmarks", Attempt(Attempt(Plan(at, Amrap("20", null, null, Line("Pull-up", "5")), ForTime(null, null, Line("Burpee", "21"))), 0), 1));
        yield return Lighten("A benchmark with nothing to lighten", Attempt(Plan(at, ForTime(null, null, Line("Run", null, ("m", "5000")))), 0));

        var recovered = Plan(at, Force("Back squat", ("5", "60")), Rest("2:00"), Renfo("3", row));
        yield return new("An active recovery", new { rule = "recover", session = recovered, description = "Récup active · 20 min" }, () =>
        {
            SessionAdjustment.Recover(recovered, "Récup active · 20 min");
            return recovered;
        });
    }

    // The form now writes these rounds as a block; the parts saved before still have them.
    private static Session Repeated(Session session, params short[] times)
    {
        session.Parts.ForEach(part => typeof(SessionPart).GetProperty(nameof(SessionPart.Times))!.SetValue(part, times[part.Position]));
        return session;
    }

    private static Session Attempt(Session session, int part)
    {
        var marked = session.Parts.Single(p => p.Position == part);
        marked.MarkAttempt(new Benchmark("test", "Test", Enum.Parse<PartType>(marked.GetType().Name.Replace("Part", "")), []), BenchmarkLevel.Rx);
        return session;
    }

    private static Case Lighten(string name, Session session, bool wodOnly = false) => new(name, new { rule = "lighten", session, wodOnly }, () =>
    {
        var (lightened, changes) = Lightened(session, wodOnly);
        return new { session = lightened, changes };
    });

    // Each change with the position of its part: the part itself is in the session.
    private static (Session Session, IEnumerable<object> Changes) Lightened(Session session, bool wodOnly)
    {
        var changes = SessionAdjustment.Lighten(session, wodOnly, StandardOf);
        return (session, changes.Select(c => new { part = c.Part.Position, c.MovementId, c.What, c.From, c.To }));
    }

    // What the page Run gives the rule: private there, and its page needs a database.
    private static StandardKind? StandardOf(PartMovement line) =>
        line.Movement is { IsSeeded: true } movement ? Standards.For(Movements.Find(movement.NameKey)?.Implements, QuantityUnit.Kg) : null;
}
