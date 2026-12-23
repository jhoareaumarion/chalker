using System.Globalization;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>An attempt against the other attempts of its version: <see cref="BenchmarkComparison"/>.</summary>
internal sealed class BenchmarkComparisons : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A first attempt", [On("2026-12-01", Fran(300))]);
        yield return Of("Another version is not compared", [On("2026-11-01", Fran(200), BenchmarkLevel.Scaled), On("2026-12-01", Fran(300))]);
        yield return Of("Another benchmark is not compared", [On("2026-11-01", Fran(200), key: "grace"), On("2026-12-01", Fran(300))]);
        yield return Of("A shorter time than the previous and the best", [On("2026-10-20", Fran(288)), On("2026-12-03", Fran(295)), On("2026-12-17", Fran(271))]);
        yield return Of("A longer time", [On("2026-12-10", Fran(271)), On("2026-12-17", Fran(302))]);
        yield return Of("Equal times: the earliest is the best", [On("2026-10-01", Fran(300)), On("2026-11-01", Fran(300)), On("2026-12-01", Fran(300))]);
        foreach (var (previous, now) in new[] { (300, 317), (300, 318), (300, 319), (300, 283), (300, 282), (100, 110), (110, 100), (100, 106), (50, 47), (50, 53) })
        {
            yield return Of($"{now} s after {previous} s", [On("2026-12-01", Fran(previous)), On("2026-12-17", Fran(now))]);
        }

        yield return Of("A finished time after a cap", [On("2026-12-01", Missing(72)), On("2026-12-17", Fran(700))]);
        yield return Of("A cap after a finished time", [On("2026-12-01", Fran(700)), On("2026-12-17", Missing(72))]);
        yield return Of("Fewer reps missing", [On("2026-11-01", Missing(20)), On("2026-12-17", Missing(15))]);
        yield return Of("More reps missing", [On("2026-11-01", Missing(15)), On("2026-12-17", Missing(20))]);
        yield return Of("A cap against an earlier finished best", [On("2026-09-02", Fran(690)), On("2026-11-20", Missing(20)), On("2026-12-17", Missing(15))]);
        yield return Of("More reps done", [On("2026-11-01", Done(60)), On("2026-11-20", Done(72))]);
        yield return Of("Fewer reps done", [On("2026-11-01", Done(72)), On("2026-11-20", Done(60))]);
        yield return Of("No rep done before", [On("2026-11-01", Done(1)), On("2026-11-20", Done(72))]);

        var mixed = new[] { On("2026-11-01", Done(60)), On("2026-11-20", Missing(20)), On("2026-12-01", Missing(15)) };
        yield return Of("Reps missing after reps done", mixed, 1);
        yield return Of("The best leaves reps done out", mixed, 2);
        yield return Of("Reps done after reps missing", [On("2026-11-01", Missing(20)), On("2026-12-01", Done(60))]);

        // AMRAPs: the order is rounds then extra reps, the figure is the total of reps.
        foreach (var (name, previous, now) in new[]
        {
            ("A round more", Cindy(17, 22), Cindy(18, 0)),
            ("A rep more", Cindy(17, 3), Cindy(17, 4)),
            ("A rep less", Cindy(17, 4), Cindy(17, 3)),
            ("The same score", Cindy(17, 3), Cindy(17, 3)),
            ("A score in reps above rounds", Cindy(4, 0), Cindy(0, 130)),
            ("A score in reps under rounds", Cindy(4, 0), Cindy(0, 110)),
            ("Rounds after a score in reps", Cindy(0, 130), Cindy(5, 0)),
            ("Two scores in reps", Cindy(0, 130), Cindy(0, 129)),
            ("A total difference of 15", Cindy(17, 22), Cindy(18, 7)),
            ("A lighter round that is still more rounds", Cindy(17, 22), Cindy(18, 7, "5", "5", "10")),
            ("The same total of reps given as reps", Cindy(2, 0), Cindy(0, 60)),
            ("More rounds for the same total", Cindy(2, 0), Cindy(3, 0, "5", "5", "10")),
            ("Exactly 6 per cent", Cindy(10, 0, "50"), Cindy(10, 30, "50")),
        })
        {
            yield return Of($"AMRAP: {name}", [On("2026-12-01", previous, key: "cindy"), On("2026-12-17", now, key: "cindy")]);
        }

        yield return Of("Chelsea: more reps", [On("2026-12-01", Emom(850), key: "chelsea"), On("2026-12-17", Emom(870), key: "chelsea")]);
        yield return Of("Chelsea: fewer reps", [On("2026-12-01", Emom(870), key: "chelsea"), On("2026-12-17", Emom(850), key: "chelsea")]);

        var later = new[] { On("2026-10-01", Fran(300)), On("2026-11-01", Fran(280)), On("2026-12-01", Fran(200)) };
        yield return Of("A later attempt changes nothing", later, 1);

        BenchmarkComparison.Attempt[] oneDay =
        [
            On("2026-12-17", Fran(310), at: "18:30"),
            On("2026-12-17", Fran(290), at: "18:30", position: 1),
            On("2026-12-17", Fran(300), at: "08:00", position: 2),
            On("2026-12-16", Fran(320), at: "23:00", position: 3),
            On("2026-12-17", Fran(305), at: "18:30", position: 1),
        ];
        for (var i = 0; i < oneDay.Length; i++)
        {
            yield return Of($"Ordered by date, time and position: attempt {i}", oneDay, i);
        }

        // The best of a list, and the best of each version.
        BenchmarkComparison.Attempt[] versions =
        [
            On("2026-11-05", Fran(400), BenchmarkLevel.Scaled), On("2026-10-01", Fran(300)), On("2026-11-01", Fran(280)),
            On("2026-12-01", Fran(350), BenchmarkLevel.Scaled), On("2026-12-02", Done(10), BenchmarkLevel.Beginner), On("2026-12-03", Done(12), BenchmarkLevel.Beginner),
        ];
        yield return Bests("Each version of a benchmark", versions);
        yield return Bests("No attempt", []);
        yield return Bests("Capped in reps done only", [On("2026-11-01", Done(60)), On("2026-11-02", Done(72))]);
        yield return Bests("Reps done beside a time", [On("2026-11-01", Done(600)), On("2026-11-02", Fran(720))]);
        yield return Bests("Equal times out of order", [On("2026-11-02", Fran(300)), On("2026-11-01", Fran(300))]);

        // Every pair of results, those without a score included.
        (string Name, SessionPart Part)[] results =
        [
            ("a time", Part(Fran(300))), ("a longer time", Part(Fran(400))), ("reps missing", Part(Missing(20))), ("reps done", Part(Done(20))),
            ("no score For Time", Planned(MadeUp.ForTime("12", null, MadeUp.Line("Thruster", "21")))),
            ("rounds", Part(Cindy(3, 2))), ("reps only", Part(Cindy(0, 40))),
            ("a max reps AMRAP", Part(MadeUp.Amrap("8", "0", "41", MadeUp.Line("Burpee", null)))),
            ("uncounted rounds", Part(MadeUp.Amrap("8", "3", "0", MadeUp.Line("Burpee", null)))),
            ("an AMRAP after a buy-in", Part(MadeUp.Amrap("8", "2", "1", MadeUp.Line("Run", null, ("m", "800")) with { BuyIn = true }, MadeUp.Line("Burpee", "10")))),
            ("an AMRAP in metres, calories, seconds and minutes", Part(MadeUp.Amrap("20", "2", "0",
                MadeUp.Line("Run", null, ("m", "200")), MadeUp.Line("Row erg", null, ("cal", "12,9")), MadeUp.Line("Plank", null, ("s", "45")), MadeUp.Line("Bike erg", "3", ("min", "1,5")), MadeUp.RestLine("1:00")))),
            ("no score AMRAP", Planned(MadeUp.Amrap("20", null, null, MadeUp.Line("Burpee", "5")))),
            ("an EMOM", Part(Emom(100))), ("no score EMOM", Planned(MadeUp.Emom("60", "10", null, MadeUp.Line("Burpee", "5")))),
            ("words", Part(MadeUp.FreeForm("Footing"))),
        ];
        foreach (var (name, result) in results)
        {
            var others = results.Select(r => r.Part).ToList();
            yield return new($"Compared: {name}", new { result, others }, () => new
            {
                differences = others.Select(other => BenchmarkComparison.Compare(result, other)),
                roundReps = result is AmrapPart amrap ? BenchmarkComparison.RoundReps(amrap) : (int?)null,
                totalReps = result is AmrapPart scored ? BenchmarkComparison.TotalReps(scored) : (int?)null,
            });
        }
    }

    private static PartFields Fran(int seconds) =>
        MadeUp.ForTime("12", string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}"), MadeUp.Line("Thruster", "21", ("kg", "43")));

    private static PartFields Missing(int reps) =>
        MadeUp.ForTime("12", null, MadeUp.Line("Thruster", "21", ("kg", "43"))) with { Outcome = ForTimeOutcome.Capped, RepsMissing = reps.ToString(CultureInfo.InvariantCulture) };

    private static PartFields Done(int reps) =>
        MadeUp.ForTime("12", null, MadeUp.Line("Thruster", "21", ("kg", "43"))) with { Outcome = ForTimeOutcome.Capped, RepsAtCap = reps.ToString(CultureInfo.InvariantCulture) };

    private static PartFields Emom(int total) => MadeUp.Emom("60", "30", total.ToString(CultureInfo.InvariantCulture), MadeUp.Line("Pull-up", "5"));

    private static PartFields Cindy(int rounds, int extra, params string[] lines)
    {
        string[] movements = ["Pull-up", "Push-up", "Air squat"];
        var reps = lines.Length > 0 ? lines : ["5", "10", "15"];
        return MadeUp.Amrap("20", rounds.ToString(CultureInfo.InvariantCulture), extra.ToString(CultureInfo.InvariantCulture), [.. reps.Select((r, i) => MadeUp.Line(movements[i], r))]);
    }

    private static SessionPart Part(PartFields fields) => MadeUp.Session(new DateTime(2026, 12, 5, 18, 30, 0), fields).Parts[0];

    private static SessionPart Planned(PartFields fields) => MadeUp.Plan(new DateTime(2026, 12, 30, 18, 30, 0), fields).Parts[0];

    /// <summary>An attempt of a version on a day; the part is at <paramref name="position"/> of its session.</summary>
    private static BenchmarkComparison.Attempt On(string day, PartFields fields, BenchmarkLevel level = BenchmarkLevel.Rx, string key = "fran", string at = "18:30", int position = 0)
    {
        var performed = DateTime.Parse($"{day} {at}", CultureInfo.InvariantCulture);
        var session = MadeUp.Session(performed, [.. Enumerable.Repeat(MadeUp.Rest("1:00"), position), fields]);
        if (!session.MarkPart(position, MadeUp.Benchmarks.Find(key), level, MadeUp.Created))
        {
            throw new InvalidOperationException($"The part is not a {key}.");
        }

        return new(session.PerformedOn, session.PerformedAt, session.Parts.Single(p => p.Position == position));
    }

    /// <summary>What to say of the attempt at <paramref name="index"/>, the last by default; the others are told by their place.</summary>
    private static Case Of(string name, BenchmarkComparison.Attempt[] attempts, int? index = null)
    {
        var of = index ?? attempts.Length - 1;
        return new(name, new { attempts, of }, () =>
        {
            var result = BenchmarkComparison.Of(attempts[of], attempts);
            return new
            {
                previous = Place(attempts, result.Previous),
                best = Place(attempts, result.Best),
                isFirst = result.IsFirst,
                isNewBest = result.IsNewBest,
                vsPrevious = result.VsPrevious,
                vsBest = result.VsBest,
            };
        });
    }

    private static Case Bests(string name, BenchmarkComparison.Attempt[] attempts) =>
        new(name, new { attempts }, () => new
        {
            best = Place(attempts, BenchmarkComparison.Best(attempts)),
            ofEachVersion = BenchmarkComparison.BestOfEachVersion(attempts),
        });

    private static int? Place(IReadOnlyList<BenchmarkComparison.Attempt> attempts, BenchmarkComparison.Attempt? attempt) =>
        attempt is null ? null : attempts.Select((a, i) => (a, i)).First(x => ReferenceEquals(x.a, attempt)).i;
}
