namespace Chalker.Domain.Tests;

// #601, ADR 0047: the mark a part carries from the form, checked against the catalogue when the session is validated.
public sealed class BenchmarkMarkInputTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 18, 30, 0);
    private static readonly MovementCatalogue Movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));
    private static readonly BenchmarkCatalogue Catalogue = BenchmarkCatalogue.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(MovementCatalogueTests.SeedFile())!, "benchmarks.json")), Movements);

    private static PartFields ForTime(string? key, string? version) =>
        new(PartType.ForTime, "21-15-9 thrusters, pull-ups", CapMinutes: "12", Outcome: ForTimeOutcome.Finished, TimeMinutes: "4", TimeSeconds: "31", BenchmarkKey: key, BenchmarkVersion: version);

    private static (SessionInput.Valid? Value, IReadOnlyList<FormError> Errors) Validate(params PartFields[] parts) =>
        SessionInput.Validate(Now, null, parts, Now, benchmarks: Catalogue);

    [Fact]
    public void A_part_of_the_benchmarks_type_keeps_its_mark()
    {
        var (value, errors) = Validate(ForTime("fran", "rx"));

        Assert.Empty(errors);
        var part = Assert.Single(value!.Parts);
        Assert.Equal(("fran", BenchmarkLevel.Rx), (part.BenchmarkKey, part.BenchmarkVersion));
    }

    [Theory]
    [InlineData("nope", "rx")]
    [InlineData("fran", "expert")]
    [InlineData("fran", null)]
    [InlineData(null, "rx")]
    [InlineData("cindy", "rx")]
    public void A_mark_the_catalogue_does_not_know_or_of_another_type_is_dropped_without_an_error(string? key, string? version)
    {
        var (value, errors) = Validate(ForTime(key, version));

        Assert.Empty(errors);
        Assert.Null(Assert.Single(value!.Parts).BenchmarkKey);
    }

    [Fact]
    public void Only_the_part_carrying_the_mark_is_marked()
    {
        var (value, _) = Validate(new PartFields(PartType.FreeForm, "Échauffement"), ForTime("fran", "scaled"));

        Assert.Equal([null, "fran"], value!.Parts.Select(p => p.BenchmarkKey));
    }

    [Fact]
    public void An_emom_benchmark_needs_its_result_because_the_lines_of_one_interval_do_not_add_up_to_it()
    {
        var lines = new LineFields[] { new(Guid.NewGuid(), "5", [new("kg", "20")], false, null, false) };
        PartFields Emom(string? key, string? total) => new(PartType.Emom, "Chelsea", IntervalSeconds: "60", IntervalCount: "30", TotalReps: total, Movements: lines, BenchmarkKey: key, BenchmarkVersion: key is null ? null : "rx");

        Assert.Equal([SessionError.ResultRequired], Validate(Emom("chelsea", null)).Errors.Select(e => e.Code));
        Assert.Empty(Validate(Emom("chelsea", "870")).Errors);
        // Any other EMOM still takes the sum of its sets when blank (#520).
        Assert.Empty(Validate(Emom(null, null)).Errors);
    }
}
