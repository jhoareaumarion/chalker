using System.Reflection;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Operations;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// From an exercise of Polar's AccessLink to a workout: <see cref="PolarWorkouts"/>. Every exercise is made up; each case
/// changes one thing of a whole one.
/// </summary>
internal sealed class PolarExercises : Subject
{
    private const string Zones = """
        [{"index":0,"lower-limit":93,"upper-limit":111,"in-zone":"PT8M"},{"index":1,"lower-limit":111,"upper-limit":130,"in-zone":"PT10M0.5S"},{"index":2,"lower-limit":130,"upper-limit":148,"in-zone":"PT15M1.5S"},{"index":3,"lower-limit":148,"upper-limit":167,"in-zone":"PT10M50S"},{"index":4,"lower-limit":167,"upper-limit":185,"in-zone":"PT0S"}]
        """;

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A whole exercise", Exercise());
        yield return Of("The least of one", """{"duration":"PT1M"}""");
        foreach (var data in new[] { "", "not json", "[]", "null", "3", "{}", """{"duration":3600}""", """{"duration":null}""" })
        {
            yield return Of($"No exercise: {(data.Length == 0 ? "an empty text" : data)}", data);
        }

        foreach (var duration in new[]
                 {
                     "PT52M", "PT1H2M3S", "PT2M0.5S", "PT2M1.5S", "PT2M1.49S", "PT2M1.501S", "PT1.S", "PT.5S", "PT.S", "PTS", "PT1M.75S", "PT1.5M", "PT0S", "-PT0S", "-PT5S", "P1D", "P1DT1H", "P1M", "P13M", "P1Y",
                     "PT90M", "PT3600S", "P", "PT", "P1DT", "", "52M", "pt52m", "PT52", "PT1M1H", "P1W", " PT52M ", "PT 52M", "PT99999999999S", "PT0.0000001S",
                 })
        {
            yield return Of($"A duration of \"{duration}\"", Exercise(duration: Quoted(duration)));
        }

        foreach (var number in new[] { "141.5", "142.5", "19", "20", "250", "251", "0", "-5", "\"142\"", "null", "true", "1e2", "99999999999", "{}" })
        {
            yield return Of($"A heart rate of {number}", Exercise(heartRate: $$"""{"average":{{number}},"maximum":{{number}}}"""));
            yield return Of($"A distance of {number}", Exercise(distance: number));
        }

        foreach (var heartRate in new[] { "null", "142", "[]", """{"average":142}""" })
        {
            yield return Of($"The heart rates are {heartRate}", Exercise(heartRate: heartRate));
        }

        // The zones: all five, or none.
        yield return Of("Zones with underscores", Exercise(zones: Zones.Replace("-limit", "_limit", StringComparison.Ordinal).Replace("in-zone", "in_zone", StringComparison.Ordinal)));
        yield return Of("Zones numbered from 1", Exercise(zones: Renumbered(1)));
        yield return Of("Zones without a number", Exercise(zones: Zones.Replace("\"index\"", "\"rank\"", StringComparison.Ordinal)));
        yield return Of("Zones the last first", Exercise(zones: $"[{string.Join(",", JsonElement.Parse(Zones).EnumerateArray().Reverse().Select(z => z.GetRawText()))}]"));
        yield return Of("A zone given twice: the first one", Exercise(zones: Zones.Replace("]", ""","x",{"index":4,"lower-limit":1,"upper-limit":2,"in-zone":"PT9S"}]""", StringComparison.Ordinal)));
        foreach (var (what, from, to) in new[]
                 {
                     ("limit out of bounds", "\"lower-limit\":93", "\"lower-limit\":19"), ("limit on a half", "\"lower-limit\":93", "\"lower-limit\":92.5"),
                     ("limit as a text", "\"lower-limit\":93", "\"lower-limit\":\"93\""), ("time that is a number", "\"PT8M\"", "480"),
                     ("negative time", "\"PT8M\"", "\"-PT8M\""), ("limit with a hyphen that is null", "\"lower-limit\":93", "\"lower-limit\":null,\"lower_limit\":94"),
                 })
        {
            yield return Of($"A zone with a {what}", Exercise(zones: Zones.Replace(from, to, StringComparison.Ordinal)));
        }

        foreach (var zones in new[] { "null", "[]", "{}", "[1,2]" })
        {
            yield return Of($"The zones are {zones}", Exercise(zones: zones));
        }

        // The samples.
        yield return Of("Heart rate and RR intervals: a chest strap", Exercise(samples: Samples(("\"0\"", "5", "90,95,100"), ("\"11\"", "null", "612,598"))));
        yield return Of("Types as numbers, names with underscores", Exercise(samples: Samples(("0", "5", "90,95,100"), ("11", "0", "612")).Replace("sample-type", "sample_type", StringComparison.Ordinal).Replace("recording-rate", "recording_rate", StringComparison.Ordinal)));
        yield return Of("RR intervals that are all 0 or missing", Exercise(samples: Samples(("\"11\"", "null", "0,null,-3,,0.4"))));
        yield return Of("An RR interval over a half", Exercise(samples: Samples(("\"11\"", "null", "0.6"))));
        yield return Of("The second list of RR intervals has one", Exercise(samples: Samples(("\"11\"", "null", "0"), ("\"11\"", "null", "700"))));
        yield return Of("Two heart rates: the first one", Exercise(samples: Samples(("\"1\"", "5", "9,9"), ("\"0\"", "5", "90,95"), ("\"0\"", "5", "120,125"))));
        yield return Of("Values of every form", Exercise(samples: Samples(("\"0\"", "5", "90, 91 ,+92,93.5,94.5,9.6e1,.97e2,98.,null,,abc,1 00,0x64,1_00,NaN,Infinity,-90,19,20,250,251,1e999"))));
        yield return Of("A list that is not a text", Exercise(samples: """[{"recording-rate":5,"sample-type":"0","data":[90,95]}]"""));
        foreach (var rate in new[] { "1", "2", "3", "5", "7", "0", "-1", "null", "\"5\"", "2.5", "3.5" })
        {
            yield return Of($"A value every {rate} s", Exercise(samples: Samples(("\"0\"", rate, "90,95,100,null,110,121,122,123"))));
        }

        foreach (var samples in new[] { "null", "[]", "{}", "[null,3]" })
        {
            yield return Of($"The samples are {samples}", Exercise(samples: samples));
        }

        // Every sport of the table, and what is not in it.
        foreach (var (sport, detail) in Sports())
        {
            yield return OfSport(sport, detail);
        }

        yield return OfSport(null, "RUNNING_TRAIL");
        yield return OfSport("RUNNING", "UNKNOWN");
        yield return OfSport("running", null);
        yield return OfSport("CURLING", "RUNNING_TRAIL");
        yield return OfSport("OTHER", "constructor");
        yield return OfSport("constructor", null);
        yield return Of("A sport that is a number", Exercise(sport: "3"));
    }

    /// <summary>The table is private: one list of it is enough.</summary>
    private static Dictionary<(string Sport, string? Detail), string>.KeyCollection Sports() =>
        ((Dictionary<(string Sport, string? Detail), string>)typeof(PolarWorkouts).GetField("Types", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!).Keys;

    private static string Quoted(string? text) => JsonSerializer.Serialize(text);

    private static string Renumbered(int first) =>
        Enumerable.Range(0, 5).Reverse().Aggregate(Zones, (zones, i) => zones.Replace($"\"index\":{i},", $"\"index\":{i + first},", StringComparison.Ordinal));

    private static string Samples(params (string Type, string Rate, string Data)[] samples) =>
        $"[{string.Join(",", samples.Select(s => $$"""{"recording-rate":{{s.Rate}},"sample-type":{{s.Type}},"data":{{Quoted(s.Data)}}}"""))}]";

    private static string Exercise(string duration = "\"PT52M10S\"", string heartRate = """{"average":142,"maximum":181}""", string distance = "8120.5", string sport = "\"RUNNING\"", string detail = "\"RUNNING_TRAIL\"", string zones = Zones, string? samples = null) =>
        $$"""{"id":"Xk3aP0","sport":{{sport}},"detailed_sport_info":{{detail}},"duration":{{duration}},"distance":{{distance}},"heart_rate":{{heartRate}},"heart_rate_zones":{{zones.Trim()}},"samples":{{samples ?? Samples(("\"0\"", "5", "0,90,95,null,121"))}}}""";

    private static Case OfSport(string? sport, string? detail) =>
        Of($"The sport {sport ?? "none"}, {detail ?? "no detail"}", Exercise(sport: Quoted(sport), detail: Quoted(detail), zones: "[]", samples: "[]"));

    private static Case Of(string name, string data) => new(name, new { data }, () =>
        PolarWorkouts.Draw(WearableRecord.Receive(WearableRecord.Polar, WearableRecord.Workout, "Xk3aP0", MadeUpWorkouts.Start, data, MadeUp.Created)));
}
