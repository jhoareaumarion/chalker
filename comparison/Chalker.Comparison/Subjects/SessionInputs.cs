using Chalker.Domain;
using static Chalker.Comparison.MadeUp;

namespace Chalker.Comparison.Subjects;

/// <summary>A session as typed: what is wrong with it, or its parts; the older formats are converted on the way.</summary>
internal sealed class SessionInputs : Subject
{
    private static readonly DateTime Now = new(2026, 12, 10, 18, 30, 0);

    private static readonly PartFields Text = FreeForm("Footing");

    private static readonly PartFields For = ForTime("10", "5:00", Line("Burpee", "10"));

    protected override IEnumerable<Case> Cases() =>
    [
        .. Sessions(),
        .. Parts().Select(p => Done(p.Name, p.Part)),
        .. Older().Select(p => Done("Older formats: " + p.Name, p.Parts)),
        .. Planned().Select(p => Of("Planned: " + p.Name, Now, null, [p.Part], planned: true)),
        .. Marked().Select(p => Of("Benchmark: " + p.Name, Now, null, [p.Part], benchmarks: true)),
        .. Blank().Select(text => Done($"Blank or not: {Shown(text)}", Text with { Description = text }, new(PartType.Rest, null, Rest: text))),
        .. Counts().Select(text => Done($"A count typed {Shown(text)}", Amrap("10", text, "1", Line("Burpee", null)), Emom("60", "", "5", Line("Burpee", "5")) with { IntervalCount = text }, For with { Outcome = ForTimeOutcome.Capped, RepsMissing = text }, For with { Times = text }, For with { BlockRounds = [text] }, Renfo("", Line("Burpee", "5")) with { Times = text }, Amrap("10", "1", text, Line("Burpee", "50"), Line("Air squat", null)), Force("Clean", ("", "60")) with { Sets = [new(text, "60")] }, Renfo("1", Line("Burpee", text)))),
        .. Durations().Select(text => Done($"A duration typed {Shown(text)}", Rest(text), Renfo("2", Line("Burpee", "5"), RestLine(text)), Emom("60", "20", "5", Line("Burpee", "5") with { Interval = text }, Line("Air squat", "5") with { Interval = "1" }))),
        .. Pairs().Select(p => Done($"Minutes {Shown(p.Minutes)} and seconds {Shown(p.Seconds)}", new PartFields(PartType.Amrap, "x", DurationMinutes: p.Minutes, DurationSeconds: p.Seconds, Rounds: "1"), new PartFields(PartType.ForTime, "x", CapMinutes: p.Minutes, CapSeconds: p.Seconds, Outcome: ForTimeOutcome.Finished, TimeMinutes: p.Minutes, TimeSeconds: p.Seconds), Force("Clean", ("1", "60")) with { CapMinutes = p.Minutes, CapSeconds = p.Seconds })),
        .. Values().Select(text => Done($"A value typed {Shown(text)}", Force("Clean", ("1", text)), Renfo("1", Line("Burpee", null, ("kg", text), ("m", text), ("cal", text), ("s", text), ("cm", text), ("min", text))))),
    ];

    private static Case Done(string name, params PartFields[] parts) => Of(name, Now, null, parts);

    private static Case Of(string name, DateTime? performed, string? notes, PartFields[] parts, DateTime? now = null, bool planned = false, bool canPlan = false, bool benchmarks = false) =>
        new(name, new { performed, notes, parts, now = now ?? Now, planned, canPlan, benchmarks }, () =>
        {
            var (value, errors) = SessionInput.Validate(performed, notes, parts, now ?? Now, planned, canPlan, benchmarks ? Benchmarks : null);
            return new { value, errors };
        });

    private static string Shown(string? text) => text is null ? "null" : "\"" + text.Replace("\n", "\\n", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal) + "\"";

    private static IEnumerable<Case> Sessions()
    {
        yield return Of("No date", null, null, [Text]);
        yield return Of("No date and nothing else right", null, new string('n', 2001), []);
        yield return Of("Now", Now, "  Bien\r\ndormi\rhier  ", [Text]);
        yield return Of("With seconds, which are not kept", Now.AddSeconds(-1), null, [Text]);
        yield return Of("A second after now", Now.AddSeconds(1), null, [Text]);
        yield return Of("A minute after now", Now.AddMinutes(1), null, [Text]);
        yield return Of("A minute after now, which makes a plan", Now.AddMinutes(1), null, [Text], canPlan: true);
        yield return Of("Now makes no plan", Now, null, [Text], canPlan: true);
        yield return Of("A plan later today", Now.AddHours(2), null, [Text], planned: true);
        yield return Of("A plan earlier today", Now.Date, null, [Text], planned: true);
        yield return Of("A plan of yesterday", Now.Date.AddMinutes(-1), null, [Text], planned: true);
        yield return Of("A plan of yesterday that a time to come would make", Now.Date.AddMinutes(-1), null, [Text], canPlan: true);
        yield return Of("A plan without a date", null, null, [Text], planned: true, canPlan: true);
        yield return Of("Notes at their limit, their line breaks counted once", Now, string.Concat(Enumerable.Repeat("a\r\n", 999)) + "bc", [Text]);
        yield return Of("Notes over their limit, after the errors of the parts", Now, new string('n', 2001), [new(null, null)]);
        yield return Of("Blank notes", Now, " \r\n ", [Text]);
        yield return Done("Ten parts", [.. Enumerable.Repeat(Text, 10)]);
        yield return Done("Eleven parts", [.. Enumerable.Repeat(Text, 11)]);
        yield return Done("Only rests", Rest("2:00"), Rest("1"));
        yield return Done("A rest between two parts", Text, Rest("2:00") with { Warmup = true, Times = "3", SourceText = "Repos" }, Text);
        yield return Done("A type not chosen among others", Text, new(null, "x"), FreeForm(""));
    }

    private static IEnumerable<string?> Blank() => [null, "", " ", "\t", "\u00a0", "\u202f \u2003", "\u200b", "\ufeff", "\r\n", "\u0085", "a\r\nb\rc\nd", " a ", new string('d', 2000), new string('d', 2001), "  " + new string('d', 2000) + "\r\n", string.Concat(Enumerable.Repeat("\U0001F4AA", 1000)), string.Concat(Enumerable.Repeat("\U0001F4AA", 1001))];

    private static IEnumerable<string?> Counts() => [null, "", " ", "0", "00", "1", " 1 ", "01", "10", "11", "50", "51", "99", "100", "120", "121", "999", "1000", "9999", "10000", "99999", "100000", "0000000001", "2147483648", "99999999999999999999", "-1", "+1", "1.0", "1,5", "1 0", "1e1", "a"];

    private static IEnumerable<string> Durations() => ["0:04", "0:05", "0:09", "0:10", "0:30", "0:59", "0:60", "1", "01", "1:00", "1:0", "1:000", "1:", ":30", ":", "0", "0:00", "", " 1:30 ", "1: 30", "1:-1", "1:30:00", "10", "10:00", "10:01", "11", "30", "30:00", "30:01", "31", "99999", "100000", "35791395", "a", "1.5"];

    private static IEnumerable<(string? Minutes, string? Seconds)> Pairs() =>
    [
        (null, null), ("", " "), ("0", null), (null, "0"), (null, "1"), ("1", null), ("0", "59"), ("0", "60"), ("1", "05"), ("119", "59"), ("120", "0"), ("120", "1"), ("599", "59"), ("600", "0"),
        ("99999", null), ("100000", null), ("a", null), (null, "a"), ("-1", "5"), (" 2 ", " 3 "), ("1,5", null),
    ];

    private static IEnumerable<string> Values() => ["", " ", "0", "0,5", "0.5", "2,5", "2,25", "2,255", "20", "82,5", " 82,5 ", "1 000", "499,99", "500", "500,5", "999", "1000", "1000,5", "10000", "99999", "100000", "100000,5", "1000000", "-1", "a", "1,2,3", "1.", ",5"];

    private static LineFields Run(string? value) => new(Movement("Run").Id, null, [new("m", value)]);

    private static LineFields Sets(LineFields line, int count, string? reps = "5") => line with { MoreSets = [.. Enumerable.Repeat(new LineSetFields(reps), count - 1)] };

    private static IEnumerable<(string Name, PartFields Part)> Parts()
    {
        var burpee = Line("Burpee", "10");
        var squat = Line("Air squat", "15");
        var push = Line("Push-up", "5");
        var rest = RestLine("1:00");

        // Every type, with words, with lines, with neither.
        foreach (var type in Enum.GetValues<PartType>())
        {
            yield return ($"{type}, nothing typed", new(type, null));
            yield return ($"{type}, words only", new(type, "Texte"));
            yield return ($"{type}, only a rest line", new(type, null, Movements: [rest]));
            yield return ($"{type}, words over the limit and a line", new(type, new string('d', 2001), Movements: [burpee]));
            yield return ($"{type}, everything typed", new(type, " Texte ", "12", "30", "3", "4", "20", "0", ForTimeOutcome.Finished, "11", "05", "7", "60", "10", [Lift("Clean").Id], [new("3", "60")], " Note ", [burpee, squat], "2", true, "Tableau\r\nblanc", "50", null, true, "fran", "rx", true, "8", ["2", "3"], "2:00"));
            yield return ($"{type}, words at the limit", new(type, new string('d', 2000)));
            foreach (var times in (string?[])[null, "0", "1", "10", "11", "x"])
            {
                yield return ($"{type}, {Shown(times)} times", new(type, "Texte", "12", null, "3", null, "20", null, ForTimeOutcome.Finished, "11", null, null, "60", "10", [Lift("Clean").Id], [new("3", "60")], Movements: [burpee], Times: times, TotalReps: "5", Rest: "1"));
            }
        }

        yield return ("A photo's text that is blank", For with { SourceText = " \r\n" });
        yield return ("A photo's text at its limit, with its spaces", For with { SourceText = " " + new string('s', 1998) + "\r\n" });
        yield return ("A photo's text over its limit", For with { SourceText = new string('s', 2001) });
        yield return ("A photo's text with an old line break", For with { SourceText = "a\rb" });
        yield return ("A warm-up in words", Text with { Warmup = true });

        // AMRAP.
        var amrap = new PartFields(PartType.Amrap, null, DurationMinutes: "12", Rounds: "3", Movements: [burpee, squat, push]);
        yield return ("AMRAP, no score", amrap with { Rounds = null });
        yield return ("AMRAP, extra reps only", amrap with { Rounds = null, ExtraReps = "4" });
        yield return ("AMRAP, both counts wrong", amrap with { Rounds = "x", ExtraReps = "y" });
        yield return ("AMRAP, extra reps told as one total, under a round", amrap with { ExtraReps = "29", TotalRound = true });
        yield return ("AMRAP, extra reps told as one total, a round", amrap with { ExtraReps = "30", TotalRound = true });
        yield return ("AMRAP, a round of extra reps, not said as a total", amrap with { ExtraReps = "30" });
        yield return ("AMRAP, a total over a round without a round done", amrap with { Rounds = "0", ExtraReps = "45", TotalRound = true });
        yield return ("AMRAP, a total over a round and rounds that are wrong", amrap with { Rounds = "x", ExtraReps = "45", TotalRound = true });
        yield return ("AMRAP, a total and nothing that counts", amrap with { ExtraReps = "45", TotalRound = true, Movements = [Line("Burpee", null)] });
        yield return ("AMRAP, a full round", amrap with { FullRound = true, ExtraReps = "x" });
        yield return ("AMRAP, a full round and no round", amrap with { FullRound = true, Rounds = "0" });
        yield return ("AMRAP, the last round by movement", amrap with { FullRound = false, Movements = [burpee with { LastRound = "10" }, squat with { LastRound = " 7 " }, push] });
        yield return ("AMRAP, the last round by movement, one over", amrap with { FullRound = false, Movements = [burpee with { LastRound = "11" }, squat with { LastRound = "x" }, push with { LastRound = "5" }] });
        yield return ("AMRAP, the last round wrong and no round", amrap with { Rounds = "0", FullRound = false, Movements = [burpee with { LastRound = "11" }] });
        yield return ("AMRAP, the last round blank and no round", amrap with { Rounds = "0", FullRound = false });
        yield return ("AMRAP, the last round of lines that count nothing", amrap with { FullRound = false, ExtraReps = "9", Movements = [Line("Burpee", null), rest] });
        yield return ("AMRAP, the last round with a rest and a line that counts nothing", amrap with { FullRound = false, Movements = [burpee with { LastRound = "3" }, rest with { LastRound = "9" }, Line("Run", null) with { LastRound = "9" }] });
        yield return ("AMRAP, the last round over the largest count", amrap with { FullRound = false, Movements = [Run("60000") with { LastRound = "60000" }, Run("60000") with { LastRound = "60000" }] });
        yield return ("AMRAP, a buy-in typed second", amrap with { FullRound = false, Movements = [burpee with { LastRound = "3" }, squat with { BuyIn = true, LastRound = "9" }, push with { LastRound = "2" }] });
        yield return ("AMRAP, only a buy-in", amrap with { Movements = [burpee with { BuyIn = true }] });
        yield return ("AMRAP, a buy-in and a rest", amrap with { Movements = [burpee with { BuyIn = true }, rest] });
        yield return ("AMRAP, an error in the lines after a buy-in", amrap with { Movements = [Line("Burpee", "x"), squat with { BuyIn = true }] });
        yield return ("AMRAP, its rounds from its sets", amrap with { Rounds = "9", FullRound = false, Movements = [Sets(burpee, 3) with { LastRound = "4" }, Sets(squat, 4) with { LastRound = "5" }] });
        yield return ("AMRAP, its rounds from its sets, the last over", amrap with { Rounds = "x", FullRound = false, Movements = [Sets(burpee, 3) with { LastRound = "6" }, Sets(squat, 4)] });
        yield return ("AMRAP, sets of one line only", amrap with { FullRound = false, Movements = [Sets(burpee, 3) with { LastRound = "20" }, squat with { LastRound = "15" }] });
        yield return ("AMRAP, with intervals and blocks, which are not its own", amrap with { BlockRounds = ["2", "x"], Movements = [burpee with { Interval = "x", Block = 1 }, squat] });

        // For Time.
        yield return ("For Time, no outcome", For with { Outcome = null });
        yield return ("For Time, no outcome and a wrong cap", For with { Outcome = null, CapMinutes = "x" });
        yield return ("For Time, at its cap", For with { TimeMinutes = "10" });
        yield return ("For Time, over its cap", For with { TimeMinutes = "10", TimeSeconds = "1" });
        yield return ("For Time, a time without a cap", For with { CapMinutes = null, TimeMinutes = "599", TimeSeconds = "59" });
        yield return ("For Time, no time", For with { TimeMinutes = null, TimeSeconds = null });
        yield return ("For Time, a wrong cap and a time", For with { CapMinutes = "121" });
        var capped = For with { Outcome = ForTimeOutcome.Capped, TimeMinutes = "x" };
        yield return ("Capped, nothing typed", capped);
        yield return ("Capped, no cap", capped with { CapMinutes = null, RepsMissing = "4" });
        yield return ("Capped, a wrong cap", capped with { CapMinutes = "x", RepsMissing = "4" });
        yield return ("Capped, reps done", capped with { RepsAtCap = "0" });
        yield return ("Capped, reps done that are wrong", capped with { RepsAtCap = "x" });
        yield return ("Capped, reps missing and reps done", capped with { RepsMissing = "4", RepsAtCap = "50" });

        // The blocks of a For Time and of a Renfo.
        foreach (var (name, part) in new[] { ("For Time", For), ("Renfo", Renfo("", burpee)) })
        {
            yield return ($"{name}, in two blocks, typed in any order", part with { BlockRounds = ["2", "3"], Movements = [push with { Block = 1 }, burpee with { Block = 0 }, squat with { Block = 1 }] });
            yield return ($"{name}, a block out of the blocks", part with { BlockRounds = ["2", "3"], Movements = [push with { Block = 9 }, burpee with { Block = -1 }] });
            yield return ($"{name}, a block without a line", part with { BlockRounds = ["2", "x", "4"], Movements = [push with { Block = 2 }, burpee with { Block = 0 }] });
            yield return ($"{name}, the rounds of two blocks wrong", part with { BlockRounds = ["0", null, "100"], Movements = [push with { Block = 2 }, burpee with { Block = 0 }, squat with { Block = 1 }] });
            yield return ($"{name}, one block of a round", part with { BlockRounds = ["1"], Times = "4" });
            yield return ($"{name}, two blocks of a round", part with { BlockRounds = ["1", "1"], Movements = [burpee, squat with { Block = 1 }] });
            yield return ($"{name}, one block of ten rounds", part with { BlockRounds = ["10"], Times = "x" });
            yield return ($"{name}, one block of eleven rounds", part with { BlockRounds = ["11"], Times = "x" });
            yield return ($"{name}, one block, in words", part with { Description = "Course", BlockRounds = ["5"], Movements = [] });
            yield return ($"{name}, two blocks, in words", part with { Description = "Course", BlockRounds = ["5", "4"], Movements = null });
            yield return ($"{name}, two blocks and an error in a line", part with { BlockRounds = ["x", "3"], Movements = [push with { Block = 1, Reps = "x" }, burpee with { Block = 0 }] });
        }

        // EMOM.
        var emom = Emom("60", "10", null, burpee);
        yield return ("EMOM, the sum of its sets", emom with { Times = "3", Movements = [Sets(burpee, 2), squat] });
        yield return ("EMOM, the sum of its sets with wrong times", emom with { Times = "11" });
        yield return ("EMOM, the sum of its sets, a rest and its minutes left out", emom with { Movements = [burpee, RestLine("5")] });
        yield return ("EMOM, nothing that counts", emom with { Movements = [Line("Burpee", null)] });
        yield return ("EMOM, the sum over the largest count", emom with { Movements = [Run("99999"), Run("1")] });
        yield return ("EMOM, the largest sum", emom with { Movements = [Run("99999")] });
        yield return ("EMOM, of a benchmark, no result", emom with { BenchmarkKey = "chelsea" });
        yield return ("EMOM, a result of 0", emom with { TotalReps = "0" });
        yield return ("EMOM, a result too large", emom with { TotalReps = "100000" });
        foreach (var length in (string?[])[null, "9", "10", "600", "601"])
        {
            yield return ($"EMOM, an interval of {Shown(length)}", emom with { IntervalSeconds = length });
        }

        foreach (var turn in (string?[][])[
            [null, null], [" ", "1:00"], ["0:30", "0:30"], ["0:30", "0:20"], ["0:30", "0:40"], ["0:20", "0:20", "0:20"], ["0:40", "0:20", "0:30"], ["1:30", "0:30"], ["0:30", "1:30"], ["2:00", "1:00"],
            ["10:00"], ["5:00", "5:00"], ["5:00", "5:00", "1:00"], ["0:09", "0:51"], ["0:30", "x", "0:30"], ["1:30"], ["0:45", null]])
        {
            yield return ($"EMOM in turn: {string.Join(", ", turn.Select(Shown))}", emom with { TotalReps = "5", Movements = [.. turn.Select(t => burpee with { Interval = t })] });
        }

        yield return ("EMOM in turn, with a rest that fills the minute", emom with { Movements = [burpee with { Interval = "0:40" }, RestLine("0:20") with { Interval = "9" }] });
        yield return ("EMOM in turn, with a rest without a duration", emom with { Movements = [burpee with { Interval = "1" }, RestLine("")] });
        yield return ("EMOM in turn, with a wrong rest", emom with { Movements = [burpee with { Interval = "x" }, RestLine("0:04")] });
        yield return ("EMOM, an interval typed on its rest only", emom with { Movements = [burpee, rest with { Interval = "0:30" }] });
        yield return ("EMOM in turn, its length wrong", emom with { IntervalCount = "x", Movements = [burpee with { Interval = "10" }, burpee with { Interval = "10" }] });

        // Force.
        var force = Force("Clean", ("3", "60"), ("2", "70"));
        yield return ("Force, no lift", force with { Lifts = null });
        yield return ("Force, a list of no lift", force with { Lifts = [] });
        yield return ("Force, one lift of two chosen", force with { Lifts = [Lift("Clean").Id, null], Sets = [new("3", "60"), new("x", "", Lift: 1)] });
        yield return ("Force, a lift without a set", force with { Lifts = [Lift("Clean").Id, Lift("Snatch").Id] });
        yield return ("Force, no set", force with { Sets = [] });
        yield return ("Force, sets not said", force with { Sets = null });
        yield return ("Force, a set of no lift", force with { Sets = [new("3", "60"), new("3", "60", Lift: 4)] });
        yield return ("Force, twenty sets", force with { Sets = [.. Enumerable.Repeat(new SetFields("3", "60"), 20)] });
        yield return ("Force, twenty-one sets", force with { Sets = [.. Enumerable.Repeat(new SetFields("3", "60"), 21)] });
        yield return ("Force, warm-up, failed and reps in reserve", force with { FirstPrSearch = true, Sets = [new("5", "20", Warmup: true), new("3", "50", RepsInReserve: -1), new("3", "60", RepsInReserve: 0), new("3", "70", RepsInReserve: 5), new("3", "75", RepsInReserve: 6), new("1", "80", Failed: true)] });
        foreach (var percent in (string?[])[null, " ", "0", "1", "80", "150", "151", "x", "7,5"])
        {
            yield return ($"Force, at {Shown(percent)} %", force with { Sets = [new("3", "60", Percent: percent)] });
        }

        yield return ("Force, everything wrong in a set", force with { Sets = [new("x", "y", Percent: "z")] });
        yield return ("Force, a note at its limit", force with { Note = " " + new string('n', 300) + " " });
        yield return ("Force, a note over its limit", force with { Note = new string('n', 301) });
        yield return ("Force, a blank note", force with { Note = " " });

        // Lines.
        yield return ("Fifteen lines", Renfo("1", [.. Enumerable.Repeat(burpee, 15)]));
        yield return ("Sixteen lines", Renfo("1", [.. Enumerable.Repeat(burpee, 16)]));
        yield return ("Twenty sets", Renfo("1", Sets(burpee, 20)));
        yield return ("Twenty-one sets", Renfo("1", Sets(burpee, 21)));
        yield return ("Warm-up sets", Renfo("1", burpee with { Warmup = true, MoreSets = [new("8"), new("6", Warmup: true)] }));
        yield return ("Errors in further sets", Renfo("1", burpee, squat with { Reps = "x", MoreSets = [new("5"), new("1000", [new("kg", "x")])] }, rest with { MoreSets = [new("2:00"), new("x")] }));
        yield return ("A rest with reps, quantities and a warm-up, which it ignores", Renfo("2", burpee, rest with { Warmup = true, Quantities = [new("kg", "x")] }));
        yield return ("Quantities without a unit, an unknown one, one twice", Renfo("1", new LineFields(Movement("Run").Id, null, [new(null, "5"), new("lb", ""), new("m", "400"), new("m", "x"), new("KG", "5")])));
        yield return ("A quantity repeated, checked as metres", Renfo("1", new LineFields(Movement("Run").Id, null, [new("kg", "5"), new("kg", "2000"), new(null, "2000"), new("kg", "5,5")])));
        yield return ("Pairs, on loads only", Renfo("1", new LineFields(Movement("DB Row").Id, "5", [new("kg", "22,5", Pair: true), new("cm", "60", Pair: true)])));
        yield return ("A standard value that is allowed", Renfo("1", new LineFields(Movement("Box jump").Id, "5", [new("cm", "60,0", Allowed: [50.8m, 60m])])));
        yield return ("A standard value that is not allowed", Renfo("1", new LineFields(Movement("Box jump").Id, "5", [new("cm", "61", Allowed: [50.8m, 60m]), new("kg", "5", Allowed: [])])));
    }

    /// <summary>The formats of before ADR 0054, and what is close to one and stays as it is.</summary>
    private static IEnumerable<(string Name, PartFields[] Parts)> Older()
    {
        var burpee = Line("Burpee", "10");
        var rest = RestLine("1:30");
        yield return ("a For Time done three times", [For with { Times = " 3 ", Movements = [burpee with { Block = 4 }] }]);
        yield return ("a For Time done three times, in blocks", [For with { Times = "3", BlockRounds = ["2"] }]);
        yield return ("a For Time done three times, of no block", [For with { Times = "3", BlockRounds = [] }]);
        yield return ("a For Time in words done three times", [For with { Description = "Course", Times = "3", Movements = null }]);
        yield return ("an attempt of an unknown benchmark, done three times", [For with { Times = "3", BenchmarkKey = "x", BenchmarkVersion = "rx" }]);
        yield return ("a rest said once for three sets", [Renfo("1", Sets(burpee, 3), rest, Sets(burpee, 2), RestLine("1:00", "2:00"), RestLine("2"))]);
        yield return ("a rest said once, beside a rest of more sets than the others", [Renfo("1", Sets(burpee, 2), rest, RestLine("1", "2", "3"))]);
        yield return ("a rest said once in a Renfo of one round, with spaces", [Renfo("4", Sets(burpee, 3), rest) with { BlockRounds = [" 1 "] }]);
        yield return ("a rest said once in a Renfo of one round", [Renfo("4", Sets(burpee, 3), rest) with { BlockRounds = ["1"] }]);
        yield return ("a rest said once in a Renfo of two rounds", [Renfo("1", Sets(burpee, 3), rest) with { BlockRounds = ["2"] }]);
        yield return ("a rest said once in a Renfo of two blocks", [Renfo("1", Sets(burpee, 3), rest) with { BlockRounds = ["1", "1"] }]);
        yield return ("a rest said once in a Renfo done twice", [Renfo("2", Sets(burpee, 3), rest)]);
        yield return ("a rest said once in a Renfo done a wrong number of times", [Renfo("0", Sets(burpee, 3), rest)]);
        yield return ("a rest said once with no times typed", [Renfo(" ", Sets(burpee, 3), rest)]);
        yield return ("a rest said once for one set", [Renfo("1", burpee, rest)]);
        yield return ("a rest said once for twenty sets", [Renfo("1", Sets(burpee, 20), rest)]);
        yield return ("a rest said once for twenty-one sets", [Renfo("1", Sets(burpee, 21), rest)]);
        yield return ("a rest that is blank, for three sets", [Renfo("1", Sets(burpee, 3), RestLine(" "))]);
        yield return ("a rest that is wrong, for three sets", [Renfo("1", Sets(burpee, 3), RestLine("0:04"))]);
        yield return ("a Renfo that is a rest", [Text, Renfo("1", rest) with { SourceText = "Repos" }, Text]);
        yield return ("a Renfo that is a rest, in one round", [Text, Renfo("3", rest) with { BlockRounds = ["1"] }]);
        yield return ("a Renfo that is a rest, twice", [Text, Renfo("2", rest)]);
        yield return ("a Renfo that is a rest, with a word", [Text, Renfo("1", rest) with { Description = "Boire" }]);
        yield return ("a Renfo that is a rest, as a warm-up", [Text, Renfo("1", rest) with { Warmup = true }]);
        yield return ("a Renfo of two rests", [Text, Renfo("1", rest, rest)]);
        yield return ("a Renfo of a rest in two sets", [Text, Renfo("1", RestLine("1", "2"))]);
        yield return ("a Renfo of a wrong rest", [Text, Renfo("1", RestLine("x"))]);
        yield return ("a Renfo of a movement alone", [Text, Renfo("1", burpee)]);
        yield return ("a Renfo that is a rest, alone", [Renfo("1", rest)]);
        yield return ("two Renfos that are rests, and a rest", [Renfo("1", rest), Rest("1"), Renfo("1", rest)]);
        yield return ("an EMOM with a rest said once", [Emom("60", "10", null, Sets(burpee, 3), rest)]);
    }

    private static IEnumerable<(string Name, PartFields Part)> Planned()
    {
        var burpee = Line("Burpee", "10");
        var amrap = new PartFields(PartType.Amrap, null, DurationMinutes: "12", Movements: [burpee]);
        yield return ("an AMRAP", amrap);
        yield return ("an AMRAP whose score is 0", amrap with { Rounds = "0", ExtraReps = " 00 ", Movements = [burpee with { LastRound = "0" }] });
        yield return ("an AMRAP with rounds", amrap with { Rounds = "3" });
        yield return ("an AMRAP with wrong rounds", amrap with { Rounds = "x" });
        yield return ("an AMRAP with extra reps", amrap with { ExtraReps = "3" });
        yield return ("an AMRAP with a last round", amrap with { Movements = [burpee with { LastRound = "3" }] });
        yield return ("an AMRAP with a wrong length and a score", amrap with { DurationMinutes = "x", Rounds = "3", Times = "x" });
        var forTime = new PartFields(PartType.ForTime, null, CapMinutes: "12", Movements: [burpee]);
        yield return ("a For Time", forTime);
        yield return ("a For Time without a cap, its outcome chosen", forTime with { CapMinutes = null, Outcome = ForTimeOutcome.Capped });
        yield return ("a For Time with minutes", forTime with { TimeMinutes = "0" });
        yield return ("a For Time with seconds", forTime with { TimeSeconds = "5" });
        yield return ("a For Time with reps missing", forTime with { RepsMissing = "5" });
        yield return ("a For Time with reps done", forTime with { RepsAtCap = "5" });
        var emom = new PartFields(PartType.Emom, null, IntervalSeconds: "60", IntervalCount: "10", Movements: [burpee]);
        yield return ("an EMOM", emom);
        yield return ("an EMOM with the sum of its sets", emom with { TotalReps = " 20 ", Times = "2" });
        yield return ("an EMOM with the sum of its sets, written another way", emom with { TotalReps = "010" });
        yield return ("an EMOM of a benchmark with the sum of its sets", emom with { TotalReps = "10", BenchmarkKey = "chelsea" });
        yield return ("an EMOM with another result", emom with { TotalReps = "11" });
        yield return ("a Force", Force("Clean", ("3", "60")));
        yield return ("a Renfo", Renfo("3", burpee));
    }

    private static IEnumerable<(string Name, PartFields Part)> Marked()
    {
        var attempt = ForTime(null, "5:12", Line("Thruster", "21", ("kg", "43"))) with { BenchmarkKey = "fran", BenchmarkVersion = "rx" };
        yield return ("an attempt", attempt);
        yield return ("scaled", attempt with { BenchmarkVersion = "scaled" });
        yield return ("for beginners", attempt with { BenchmarkVersion = "beginner" });
        yield return ("an unknown version", attempt with { BenchmarkVersion = "RX" });
        yield return ("no version", attempt with { BenchmarkVersion = null });
        yield return ("an unknown benchmark", attempt with { BenchmarkKey = "x" });
        yield return ("another type", new(PartType.Amrap, "Texte", DurationMinutes: "5", Rounds: "1", BenchmarkKey: "fran", BenchmarkVersion: "rx"));
        yield return ("done three times, which stays", attempt with { Times = "3" });
        yield return ("done three times, without a version", attempt with { Times = "3", BenchmarkVersion = null });
        yield return ("done three times, a benchmark of another type", attempt with { Times = "3", BenchmarkKey = "cindy" });
        yield return ("an AMRAP", new(PartType.Amrap, "Texte", DurationMinutes: "20", Rounds: "12", BenchmarkKey: "cindy", BenchmarkVersion: "rx"));
    }
}
