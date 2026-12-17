using System.Globalization;

namespace Chalker.Domain.Tests;

// ADR 0047, #616: what an attempt changes against the prescription of its version, derived on each view.
public sealed class BenchmarkPrescriptionTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 18, 30, 0);
    private static readonly MovementCatalogue Movements = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));
    private static readonly BenchmarkCatalogue Catalogue = BenchmarkCatalogue.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(MovementCatalogueTests.SeedFile())!, "benchmarks.json")), Movements);
    private static readonly Dictionary<string, Movement> Loaded = [];

    /// <summary>The form of a part as <c>PartForm.ForBenchmark</c> fills it, to change before saving.</summary>
    private sealed class Draft(Benchmark benchmark, BenchmarkVersion version, BenchmarkLoads loads)
    {
        public string? Description = version.Description;
        public string? Duration = version.DurationSeconds is { } d ? (d / 60).ToString(CultureInfo.InvariantCulture) : null;
        public string? Cap = version.TimeCapSeconds is { } c ? (c / 60).ToString(CultureInfo.InvariantCulture) : null;
        public string? IntervalSeconds = version.IntervalSeconds?.ToString(CultureInfo.InvariantCulture);
        public string? IntervalCount = version.IntervalCount?.ToString(CultureInfo.InvariantCulture);
        public string? Times;
        public List<DraftLine> Lines = [.. version.Lines.Select(l => new DraftLine(
            l.Movement,
            [.. l.Reps.Select(r => r?.ToString(CultureInfo.InvariantCulture))],
            l.Load is { } load ? [("kg", load.For(loads))] : l.Quantities.Count > 0 ? [(Domain.Quantity.Code(l.Quantities[0].Unit), l.Quantities[0].Value)] : []))];

        public SessionPart Part()
        {
            var lines = Lines.Select(l => new LineFields(
                Movement(l.Name).Id,
                l.Reps[0],
                [.. l.Quantities.Select(q => new QuantityFields(q.Unit, q.Value.ToString(CultureInfo.InvariantCulture)))],
                MoreSets: [.. l.Reps.Skip(1).Select(r => new LineSetFields(r, [.. l.Quantities.Select(q => new QuantityFields(q.Unit, q.Value.ToString(CultureInfo.InvariantCulture)))]))])).ToList();
            var fields = benchmark.Type switch
            {
                PartType.Amrap => new PartFields(PartType.Amrap, Description, Duration, "0", "5", "0"),
                PartType.Emom => new PartFields(PartType.Emom, Description, IntervalSeconds: IntervalSeconds, IntervalCount: IntervalCount, TotalReps: "100"),
                _ => new PartFields(PartType.ForTime, Description, CapMinutes: Cap, Outcome: ForTimeOutcome.Finished, TimeMinutes: "4", TimeSeconds: "31"),
            };
            var (value, errors) = SessionInput.Validate(Now, null, [fields with { Movements = lines, Times = Times, BenchmarkKey = benchmark.Key, BenchmarkVersion = BenchmarkCatalogue.Code(version.Level) }], Now, benchmarks: Catalogue);
            Assert.Empty(errors);
            var part = value!.Parts[0];
            foreach (var line in part.Movements)
            {
                typeof(PartMovement).GetProperty(nameof(PartMovement.Movement))!.SetValue(line, Loaded.Values.First(m => m.Id == line.MovementId));
            }

            return part;
        }

        private static Movement Movement(string name)
        {
            if (!Loaded.TryGetValue(name, out var movement))
            {
                Loaded[name] = movement = Domain.Movement.Seeded(name, Movements.Find(Domain.Movement.KeyOf(name))!.IsLift, DateTimeOffset.UnixEpoch);
            }

            return movement;
        }
    }

    private sealed class DraftLine(string name, List<string?> reps, List<(string Unit, decimal Value)> quantities)
    {
        public string Name { get; set; } = name;

        public List<string?> Reps { get; } = reps;

        public List<(string Unit, decimal Value)> Quantities { get; } = quantities;
    }

    private static IReadOnlyList<PrescriptionDifference> Differences(string key, BenchmarkLevel level, Action<Draft>? change = null, BenchmarkLoads? loads = BenchmarkLoads.Men, BenchmarkLoads form = BenchmarkLoads.Men)
    {
        var benchmark = Catalogue.Find(key)!;
        var version = benchmark.Version(level);
        var draft = new Draft(benchmark, version, form);
        change?.Invoke(draft);
        return BenchmarkPrescription.Differences(draft.Part(), version, loads);
    }

    [Fact]
    public void A_part_saved_untouched_from_the_filled_form_is_not_modified_for_every_version_and_column()
    {
        foreach (var benchmark in Catalogue.All)
        {
            foreach (var version in benchmark.Versions)
            {
                foreach (var loads in new[] { BenchmarkLoads.Men, BenchmarkLoads.Women })
                {
                    Assert.True(Differences(benchmark.Key, version.Level, null, loads, loads).Count == 0, $"{benchmark.Key} {version.Level} {loads}");
                }
            }
        }
    }

    [Fact]
    public void A_cap_is_compared_on_a_for_time()
    {
        Assert.Equal([new PrescriptionDifference(PrescriptionChange.TimeCap, Prescribed: 720)], Differences("fran", BenchmarkLevel.Rx, d => d.Cap = "10"));
    }

    [Fact]
    public void A_duration_is_compared_on_an_amrap()
    {
        Assert.Equal([new PrescriptionDifference(PrescriptionChange.Duration, Prescribed: 1200)], Differences("cindy", BenchmarkLevel.Rx, d => d.Duration = "15"));
    }

    [Fact]
    public void The_interval_and_their_number_are_compared_on_an_emom()
    {
        Assert.Equal(
            [new PrescriptionDifference(PrescriptionChange.IntervalSeconds, Prescribed: 60), new PrescriptionDifference(PrescriptionChange.IntervalCount, Prescribed: 30)],
            Differences("chelsea", BenchmarkLevel.Rx, d => (d.IntervalSeconds, d.IntervalCount) = ("90", "20")));
    }

    [Fact]
    public void Doing_the_part_several_times_is_a_change()
    {
        Assert.Equal([new PrescriptionDifference(PrescriptionChange.Times, Prescribed: 1)], Differences("fran", BenchmarkLevel.Rx, d => d.Times = "2"));
    }

    [Fact]
    public void A_replaced_movement_is_told_with_the_prescribed_one()
    {
        Assert.Equal([new PrescriptionDifference(PrescriptionChange.Movement, 1, "Pull-up")], Differences("fran", BenchmarkLevel.Rx, d => d.Lines[1].Name = "Ring row"));
    }

    [Fact]
    public void A_set_added_or_removed_changes_the_number_of_sets_and_not_the_reps()
    {
        Assert.Equal([new PrescriptionDifference(PrescriptionChange.Sets, 1, "Pull-up", 3)], Differences("fran", BenchmarkLevel.Rx, d => d.Lines[1].Reps.Add("5")));
        Assert.Equal([new PrescriptionDifference(PrescriptionChange.Sets, 1, "Pull-up", 3)], Differences("fran", BenchmarkLevel.Rx, d => d.Lines[1].Reps.RemoveAt(2)));
    }

    [Fact]
    public void Other_reps_change_the_line_once()
    {
        Assert.Equal([new PrescriptionDifference(PrescriptionChange.Reps, 1, "Pull-up")], Differences("fran", BenchmarkLevel.Rx, d => (d.Lines[1].Reps[0], d.Lines[1].Reps[1], d.Lines[1].Reps[2]) = ("12", "9", "6")));
    }

    [Fact]
    public void A_line_added_or_removed_is_told()
    {
        Assert.Equal([new PrescriptionDifference(PrescriptionChange.LineAdded, 2, "Pull-up")], Differences("fran", BenchmarkLevel.Rx, d => d.Lines.Add(new("Pull-up", ["5"], []))));
        Assert.Equal([new PrescriptionDifference(PrescriptionChange.LineRemoved, 1, "Pull-up")], Differences("fran", BenchmarkLevel.Rx, d => d.Lines.RemoveAt(1)));
    }

    [Fact]
    public void A_load_is_compared_with_the_column_of_the_current_choice_and_the_other_column_is_a_change()
    {
        // Saved with the load of women (29 kg); the athlete follows men (43 kg) now: modified. Back to women: it is not.
        var change = new PrescriptionDifference(PrescriptionChange.Quantity, 0, "Thruster", 43, QuantityUnit.Kg);
        Assert.Equal([change], Differences("fran", BenchmarkLevel.Rx, null, BenchmarkLoads.Men, BenchmarkLoads.Women));
        Assert.Empty(Differences("fran", BenchmarkLevel.Rx, null, BenchmarkLoads.Women, BenchmarkLoads.Women));
        Assert.Equal([change], Differences("fran", BenchmarkLevel.Rx, d => d.Lines[0].Quantities[0] = ("kg", 35m)));
    }

    [Fact]
    public void Loads_are_not_compared_while_the_athlete_has_not_chosen()
    {
        Assert.Empty(Differences("fran", BenchmarkLevel.Rx, d => d.Lines[0].Quantities[0] = ("kg", 35m), loads: null));
        Assert.Empty(Differences("fran", BenchmarkLevel.Rx, d => d.Lines[0].Quantities.Clear(), loads: null));
        // Anything else still counts.
        Assert.Single(Differences("fran", BenchmarkLevel.Rx, d => d.Lines[1].Reps[0] = "20", loads: null));
    }

    [Fact]
    public void A_quantity_the_version_prescribes_without_a_load_is_compared()
    {
        Assert.Equal(
            [new PrescriptionDifference(PrescriptionChange.Quantity, 0, "Run", 400, QuantityUnit.M)],
            Differences("helen", BenchmarkLevel.Rx, d => d.Lines[0].Quantities[0] = ("m", 300m)));
    }

    [Fact]
    public void A_quantity_the_version_leaves_out_is_not_compared()
    {
        Assert.Empty(Differences("fran", BenchmarkLevel.Rx, d => d.Lines[1].Quantities.Add(("cm", 50m))));
    }

    [Fact]
    public void The_description_is_not_compared()
    {
        Assert.Empty(Differences("murph", BenchmarkLevel.Rx, d => d.Description = "Sans gilet, en deux fois."));
    }
}
