namespace Chalker.Domain.Tests;

// ADR 0047, #615: the seeded benchmarks and the validator of their file.
public sealed class BenchmarkCatalogueTests
{
    private static readonly MovementCatalogue Movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));
    private static readonly BenchmarkCatalogue Committed = BenchmarkCatalogue.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(MovementCatalogueTests.SeedFile())!, "benchmarks.json")), Movements);

    [Fact]
    public void The_committed_file_holds_the_14_benchmarks_of_the_adr()
    {
        Assert.Equal(
            ["fran", "grace", "isabel", "diane", "elizabeth", "jackie", "karen", "helen", "nancy", "annie", "cindy", "chelsea", "dt", "murph"],
            Committed.All.Select(b => b.Key));
        Assert.Equal(["Fran", "Grace", "Isabel", "Diane", "Elizabeth", "Jackie", "Karen", "Helen", "Nancy", "Annie", "Cindy", "Chelsea", "DT", "Murph"], Committed.All.Select(b => b.Name));
        Assert.Equal(PartType.Amrap, Committed.Find("cindy")!.Type);
        Assert.Equal(PartType.Emom, Committed.Find("chelsea")!.Type);
        Assert.Equal(12, Committed.All.Count(b => b.Type == PartType.ForTime));
    }

    [Fact]
    public void Every_benchmark_has_the_three_versions_and_every_movement_is_in_the_catalogue()
    {
        Assert.All(Committed.All, b =>
        {
            Assert.Equal([BenchmarkLevel.Rx, BenchmarkLevel.Scaled, BenchmarkLevel.Beginner], b.Versions.Select(v => v.Level));
            Assert.All(b.Versions.SelectMany(v => v.Lines), l => Assert.Equal(l.Movement, Movements.Find(Movement.KeyOf(l.Movement))?.Name));
        });
        Assert.Equal(99, Committed.All.SelectMany(b => b.Versions).Sum(v => v.Lines.Count));
    }

    [Fact]
    public void Fran_is_a_line_per_movement_with_a_set_per_round_and_loads_for_women_and_men()
    {
        var fran = Committed.Find("fran")!;
        var rx = fran.Version(BenchmarkLevel.Rx);

        Assert.Equal(720, rx.TimeCapSeconds);
        Assert.Null(rx.DurationSeconds);
        Assert.Equal(["Thruster", "Pull-up"], rx.Lines.Select(l => l.Movement));
        Assert.Equal([21, 15, 9], rx.Lines[0].Reps);
        Assert.Equal(new BenchmarkLoad(43m, 29m), rx.Lines[0].Load);
        Assert.Equal((43m, 29m), (rx.Lines[0].Load!.For(BenchmarkLoads.Men), rx.Lines[0].Load!.For(BenchmarkLoads.Women)));
        Assert.Null(rx.Lines[1].Load);
        Assert.Equal([12, 9, 6], fran.Version(BenchmarkLevel.Scaled).Lines[1].Reps);
        Assert.Equal("Ring row", fran.Version(BenchmarkLevel.Beginner).Lines[1].Movement);
    }

    [Fact]
    public void A_run_is_a_set_per_round_with_its_distance_and_text_holds_what_the_fields_cannot()
    {
        var helen = Committed.Find("helen")!.Version(BenchmarkLevel.Rx);
        Assert.Equal([null, null, null], helen.Lines[0].Reps);
        Assert.Equal([(QuantityUnit.M, 400m)], helen.Lines[0].Quantities);
        Assert.Equal(new BenchmarkLoad(24m, 16m), helen.Lines[1].Load);

        var murph = Committed.Find("murph")!;
        Assert.Contains("gilet", murph.Version(BenchmarkLevel.Rx).Description, StringComparison.Ordinal);
        Assert.Null(murph.Version(BenchmarkLevel.Scaled).Description);
        Assert.Equal(3600, murph.Version(BenchmarkLevel.Beginner).TimeCapSeconds);

        var cindy = Committed.Find("cindy")!;
        Assert.Equal((1200, 720), (cindy.Version(BenchmarkLevel.Rx).DurationSeconds, cindy.Version(BenchmarkLevel.Beginner).DurationSeconds));
        var chelsea = Committed.Find("chelsea")!;
        Assert.Equal((60, 30), (chelsea.Version(BenchmarkLevel.Rx).IntervalSeconds, chelsea.Version(BenchmarkLevel.Rx).IntervalCount));
        Assert.Equal(20, chelsea.Version(BenchmarkLevel.Beginner).IntervalCount);
    }

    [Theory]
    [InlineData("rx", BenchmarkLevel.Rx)]
    [InlineData("scaled", BenchmarkLevel.Scaled)]
    [InlineData("beginner", BenchmarkLevel.Beginner)]
    public void A_level_has_a_stored_code(string code, BenchmarkLevel level)
    {
        Assert.Equal(code, BenchmarkCatalogue.Code(level));
        Assert.Equal(level, BenchmarkCatalogue.LevelFromCode(code));
    }

    [Fact]
    public void An_unknown_key_or_code_counts_as_none()
    {
        Assert.Null(Committed.Find("barbara"));
        Assert.Null(Committed.Find(null));
        Assert.Null(BenchmarkCatalogue.LevelFromCode("intermediate"));
    }

    [Fact]
    public void A_part_is_an_attempt_only_of_a_benchmark_of_its_type()
    {
        var part = new AmrapPart(null, 1200, 10, 3);
        part.MarkAttempt(Committed.Find("cindy")!, BenchmarkLevel.Scaled);
        Assert.Equal(("cindy", BenchmarkLevel.Scaled), (part.BenchmarkKey, part.BenchmarkVersion));

        Assert.Throws<InvalidOperationException>(() => part.MarkAttempt(Committed.Find("fran")!, BenchmarkLevel.Rx));
        Assert.Throws<InvalidOperationException>(() => new FreeFormPart("WOD").MarkAttempt(Committed.Find("fran")!, BenchmarkLevel.Rx));

        part.Unmark();
        Assert.Equal((null, null), (part.BenchmarkKey, part.BenchmarkVersion));
    }

    private const string Rx = """{ "timeCapSeconds": 600, "lines": [{ "movement": "Thruster", "reps": [21, 15, 9], "load": { "men": 43, "women": 29 } }] }""";

    private static string File1(string benchmark) => $$"""{ "benchmarks": [{{benchmark}}] }""";

    private static string Benchmark(string key = "fran", string name = "Fran", string type = "for_time", string rx = Rx, string? scaled = Rx, string beginner = Rx) =>
        $$"""{ "key": "{{key}}", "name": "{{name}}", "type": "{{type}}", "versions": { "rx": {{rx}}, {{(scaled is null ? "" : $"\"scaled\": {scaled},")}} "beginner": {{beginner}} } }""";

    private static IReadOnlyList<string> Errors(string json) =>
        Assert.Throws<InvalidCatalogueException>(() => BenchmarkCatalogue.Parse(json, Movements)).Errors;

    [Fact]
    public void A_valid_file_parses()
    {
        var catalogue = BenchmarkCatalogue.Parse(File1(Benchmark()), Movements);
        Assert.Equal("fran", Assert.Single(catalogue.All).Key);
    }

    [Fact]
    public void Keys_and_names_are_unique_and_keys_are_slugs()
    {
        Assert.Contains(Errors(File1(Benchmark() + "," + Benchmark(name: "Other"))), e => e.Contains("listed twice", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark() + "," + Benchmark(key: "fran-2", name: "fran"))), e => e.Contains("'fran' is listed twice", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(key: "Fran"))), e => e.Contains("slug", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(name: " "))), e => e.Contains("'name' is required", StringComparison.Ordinal));
    }

    [Fact]
    public void A_benchmark_has_the_three_versions_and_a_scored_type()
    {
        Assert.Contains(Errors(File1(Benchmark(scaled: null))), e => e.Contains("'fran' scaled: the version is missing", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(type: "strength"))), e => e.Contains("'type' is one of", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(type: "free_form"))), e => e.Contains("'type' is one of", StringComparison.Ordinal));
        Assert.Contains(Errors("""{ "benchmarks": [] }"""), e => e.Contains("no benchmark", StringComparison.Ordinal));
        Assert.Contains(Errors("""{ "benchmarks": [{ "key": "fran", "level": "rx" }] }"""), e => e.Contains("not valid", StringComparison.Ordinal));
    }

    [Fact]
    public void A_version_has_the_parameters_of_its_type_only()
    {
        Assert.Contains(Errors(File1(Benchmark(type: "amrap"))), e => e.Contains("'durationSeconds' is required", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(type: "amrap"))), e => e.Contains("'timeCapSeconds' does not apply", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(type: "emom"))), e => e.Contains("'intervalCount' is required", StringComparison.Ordinal));
        var noCap = """{ "lines": [{ "movement": "Pull-up", "reps": [5] }] }""";
        Assert.Contains(Errors(File1(Benchmark(rx: noCap))), e => e.Contains("'fran' rx: 'timeCapSeconds' is required", StringComparison.Ordinal));
    }

    [Fact]
    public void Movements_are_known_and_written_as_in_the_catalogue()
    {
        Assert.Contains(Errors(File1(Benchmark(rx: """{ "timeCapSeconds": 600, "lines": [{ "movement": "Burpee pull-up", "reps": [5] }] }"""))), e => e.Contains("not in movements.json", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(rx: """{ "timeCapSeconds": 600, "lines": [{ "movement": "pull-up", "reps": [5] }] }"""))), e => e.Contains("not in movements.json", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(rx: """{ "timeCapSeconds": 600, "lines": [{ "movement": "Rest", "sets": 1, "quantities": [{ "unit": "s", "value": 60 }] }] }"""))), e => e.Contains("the rest", StringComparison.Ordinal));
    }

    [Fact]
    public void A_load_is_on_a_movement_that_takes_one_and_other_quantities_are_not_on_a_lift()
    {
        Assert.Contains(Errors(File1(Benchmark(rx: """{ "timeCapSeconds": 600, "lines": [{ "movement": "Pull-up", "reps": [5], "load": { "men": 10, "women": 5 } }] }"""))), e => e.Contains("takes no load", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(rx: """{ "timeCapSeconds": 600, "lines": [{ "movement": "Thruster", "reps": [5], "load": { "men": 43 } }] }"""))), e => e.Contains("'men' and 'women'", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(rx: """{ "timeCapSeconds": 600, "lines": [{ "movement": "Thruster", "reps": [5], "load": { "men": 501, "women": 29 } }] }"""))), e => e.Contains("'men' and 'women'", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(rx: """{ "timeCapSeconds": 600, "lines": [{ "movement": "Thruster", "reps": [5], "quantities": [{ "unit": "m", "value": 100 }] }] }"""))), e => e.Contains("a lift takes a load only", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(rx: """{ "timeCapSeconds": 600, "lines": [{ "movement": "Run", "sets": 1, "quantities": [{ "unit": "kg", "value": 10 }] }] }"""))), e => e.Contains("is not a unit of a quantity", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(rx: """{ "timeCapSeconds": 600, "lines": [{ "movement": "Run", "sets": 1, "quantities": [{ "unit": "m", "value": 100000 }] }] }"""))), e => e.Contains("at most", StringComparison.Ordinal));
    }

    [Fact]
    public void Lines_sets_and_reps_stay_within_the_form()
    {
        var sixteen = string.Join(", ", Enumerable.Repeat("""{ "movement": "Pull-up", "reps": [5] }""", 16));
        Assert.Contains(Errors(File1(Benchmark(rx: $$"""{ "timeCapSeconds": 600, "lines": [{{sixteen}}] }"""))), e => e.Contains("1 to 15 lines", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(rx: """{ "timeCapSeconds": 600, "lines": [] }"""))), e => e.Contains("1 to 15 lines", StringComparison.Ordinal));
        var twentyOne = string.Join(", ", Enumerable.Repeat("1", 21));
        Assert.Contains(Errors(File1(Benchmark(rx: $$"""{ "timeCapSeconds": 600, "lines": [{ "movement": "Pull-up", "reps": [{{twentyOne}}] }] }"""))), e => e.Contains("1 to 20 sets", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(rx: """{ "timeCapSeconds": 600, "lines": [{ "movement": "Pull-up", "reps": [1000] }] }"""))), e => e.Contains("reps are 1 to 999", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(rx: """{ "timeCapSeconds": 600, "lines": [{ "movement": "Pull-up", "sets": 3 }] }"""))), e => e.Contains("a line without reps has a quantity", StringComparison.Ordinal));
        Assert.Contains(Errors(File1(Benchmark(rx: """{ "timeCapSeconds": 600, "lines": [{ "movement": "Pull-up", "reps": [5], "sets": 3 }] }"""))), e => e.Contains("'sets' is only for a line without reps", StringComparison.Ordinal));
    }
}
