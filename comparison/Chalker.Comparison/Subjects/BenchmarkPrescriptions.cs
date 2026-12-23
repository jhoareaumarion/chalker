using System.Globalization;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>What an attempt changes against its benchmark version: <see cref="BenchmarkPrescription"/>.</summary>
internal sealed class BenchmarkPrescriptions : Subject
{
    private static readonly DateTime Evening = new(2026, 12, 5, 18, 30, 0);

    private static readonly string[] OneOfEachType = ["fran", "cindy", "chelsea"];

    private static readonly Sex[] Columns = [Sex.Men, Sex.Women];

    protected override IEnumerable<Case> Cases()
    {
        // Every version of every benchmark, done as the form fills it, with each column against each choice.
        foreach (var benchmark in MadeUp.Benchmarks.All)
        {
            var done = (from version in benchmark.Versions
                        from form in Columns
                        select new { part = new Draft(benchmark, version, form).Part(), version, loads = (Sex?)form }).ToList();
            yield return new($"{benchmark.Key} as filled", new { done }, () => done.Select(d => BenchmarkPrescription.Differences(d.part, d.version, d.loads)));
        }

        yield return Change("fran", "a lower cap", d => d.Cap = "10");
        yield return Change("fran", "no cap", d => d.Cap = null);
        // The form keeps the times of a For Time as the rounds of its one block, and those of an AMRAP as its times.
        yield return Change("fran", "done in two rounds", d => d.Times = "2");
        yield return Change("cindy", "done twice", d => d.Times = "2");
        yield return Change("fran", "another movement", d => d.Lines[1].Name = "Ring row");
        yield return Change("fran", "a set more", d => d.Lines[1].Reps.Add("5"));
        yield return Change("fran", "a set less", d => d.Lines[1].Reps.RemoveAt(2));
        yield return Change("fran", "other reps", d => d.Lines[1].Reps = ["12", "9", "6"]);
        yield return Change("fran", "other reps in the last set only", d => d.Lines[1].Reps[2] = "8");
        yield return Change("fran", "a set without reps", d => d.Lines[1].Reps[0] = null);
        yield return Change("fran", "a line more", d => d.Lines.Add(new("Pull-up", ["5"], [])));
        yield return Change("fran", "two lines more", d => d.Lines.AddRange([new("Burpee", ["5"], []), new("Box jump", ["5"], [])]));
        yield return Change("fran", "a line less", d => d.Lines.RemoveAt(1));
        yield return Change("fran", "no line left but the first", d => d.Lines.RemoveRange(1, d.Lines.Count - 1));
        yield return Change("fran", "lines in another order", d => d.Lines.Reverse());
        yield return Change("fran", "another load", d => d.Lines[0].Quantities[0] = ("kg", "35"));
        yield return Change("fran", "the same load with a decimal", d => d.Lines[0].Quantities[0] = ("kg", "43,0"));
        yield return Change("fran", "a load left out", d => d.Lines[0].Quantities.Clear());
        yield return Change("fran", "a load on one set only", d => d.Lines[0].SetQuantities[1] = []);
        yield return Change("fran", "another load on the last set only", d => d.Lines[0].SetQuantities[2] = [("kg", "45")]);
        yield return Change("fran", "another load, while no column is chosen", d => d.Lines[0].Quantities[0] = ("kg", "35"), loads: null);
        yield return Change("fran", "other reps, while no column is chosen", d => d.Lines[1].Reps[0] = "20", loads: null);
        yield return Change("fran", "the load of women against men", loads: Sex.Men, form: Sex.Women);
        yield return Change("fran", "the load of men against women", loads: Sex.Women, form: Sex.Men);
        yield return Change("fran", "a quantity the version leaves out", d => d.Lines[1].Quantities.Add(("cm", "50")));
        yield return Change("fran", "a description of its own", d => d.Description = "Sans gilet, en deux fois.");
        yield return Change("fran", "everything at once", d =>
        {
            d.Cap = "20";
            d.Times = "3";
            d.Lines[0].Name = "Wall ball";
            d.Lines[0].Reps.Add("3");
            d.Lines[0].Quantities[0] = ("kg", "9");
            d.Lines[1].Reps[1] = "1";
            d.Lines.Add(new("Burpee", ["5"], []));
        });
        yield return Change("helen", "a shorter run", d => d.Lines[0].Quantities[0] = ("m", "300"));
        yield return Change("helen", "a run left without its distance", d => d.Lines[0].Quantities.Clear());
        yield return Change("helen", "a run in another unit", d => d.Lines[0].Quantities[0] = ("cal", "400"));
        yield return Change("cindy", "a shorter AMRAP", d => d.Duration = "15");
        yield return Change("chelsea", "other intervals", d => d.IntervalSeconds = "90");
        yield return Change("chelsea", "fewer intervals", d => d.IntervalCount = "20");
        yield return Change("chelsea", "other intervals and fewer", d => (d.IntervalSeconds, d.IntervalCount) = ("90", "20"));

        // Versions that the seed has not, to reach what it does not prescribe.
        var lines = new LineFields[] { MadeUp.Line("Thruster", "10", ("kg", "40"), ("m", "20")), MadeUp.Line("Pull-up", "5") };
        BenchmarkLine[] prescribed =
        [
            new("Thruster", [10], null, [(QuantityUnit.Kg, 40m), (QuantityUnit.M, 20m)]),
            new("Pull-up", [5], null, []),
        ];
        var amrap = Part(MadeUp.Amrap("10", "3", "0", lines));
        var forTime = Part(MadeUp.ForTime("10", "8:00", lines));
        var emom = Part(MadeUp.Emom("90", "10", "50", lines));
        var bare = new BenchmarkVersion(BenchmarkLevel.Rx, null, null, null, null, null, prescribed);
        yield return Of("An AMRAP whose version has no duration", amrap, bare);
        yield return Of("An EMOM whose version has no interval", emom, bare);
        yield return Of("A For Time with a cap whose version has none", forTime, bare);
        yield return Of("A version with a number of intervals only", emom, bare with { IntervalCount = 12 });
        yield return Of("A version with an interval only", emom, bare with { IntervalSeconds = 60 });
        yield return Of("A Renfo against a version", Part(MadeUp.Renfo("1", lines)), bare with { DurationSeconds = 600, TimeCapSeconds = 600 });
        yield return Of("A free part against a version", Part(MadeUp.FreeForm("Footing")), bare);
        yield return Of("Two quantities of a line, both changed", forTime, bare with { TimeCapSeconds = 600, Lines = [prescribed[0] with { Quantities = [(QuantityUnit.Kg, 50m), (QuantityUnit.M, 25m)] }, prescribed[1]] });
        yield return Of("A load beside other quantities", forTime, bare with { TimeCapSeconds = 600, Lines = [prescribed[0] with { Load = new(50, 40), Quantities = [(QuantityUnit.M, 99m)] }, prescribed[1]] });
        yield return Of("A line whose reps are not given by the version", forTime, bare with { TimeCapSeconds = 600, Lines = [prescribed[0], prescribed[1] with { Reps = [null] }] });
        // As on the phone when the movement of a line is not there: its name is null. A movement that the app does not
        // know, taken out of what MadeUp loaded.
        var unknown = MadeUp.Movement("Unknown movement");
        var unloaded = Part(MadeUp.ForTime("10", "8:00", new LineFields(unknown.Id, "10"), new LineFields(unknown.Id, "5")));
        foreach (var line in unloaded.Movements)
        {
            typeof(PartMovement).GetProperty(nameof(PartMovement.Movement))!.SetValue(line, null);
        }

        yield return Of("A movement that is not loaded, on a line of the version and on a line more", unloaded, bare with { TimeCapSeconds = 600, Lines = [new("Thruster", [10], null, [])] });

        // Every part of the ready-made sessions, against a version of each type.
        BenchmarkVersion[] versions = [.. OneOfEachType.Select(key => MadeUp.Benchmarks.Find(key)!.Version(BenchmarkLevel.Rx))];
        foreach (var (name, session) in MadeUp.Sessions())
        {
            var parts = session.Parts.OrderBy(p => p.Position).ToList();
            yield return new($"Session: {name}", new { parts, versions },
                () => parts.Select(p => versions.Select(v => BenchmarkPrescription.Differences(p, v, Sex.Men))));
        }
    }

    private static SessionPart Part(PartFields fields) => MadeUp.Session(Evening, fields).Parts[0];

    private static Case Of(string name, SessionPart part, BenchmarkVersion version, Sex? loads = Sex.Men) =>
        new(name, new { part, version, loads }, () => BenchmarkPrescription.Differences(part, version, loads));

    private static Case Change(string key, string name, Action<Draft>? change = null, Sex? loads = Sex.Men, Sex form = Sex.Men)
    {
        var benchmark = MadeUp.Benchmarks.Find(key)!;
        var version = benchmark.Version(BenchmarkLevel.Rx);
        var draft = new Draft(benchmark, version, form);
        change?.Invoke(draft);
        return Of($"{key}, {name}", draft.Part(), version, loads);
    }

    /// <summary>A part as the form fills it from a version, to change before it is saved.</summary>
    private sealed class Draft(Benchmark benchmark, BenchmarkVersion version, Sex form)
    {
        public string? Description = version.Description;
        public string? Duration = version.DurationSeconds is { } d ? Text(d / 60) : null;
        public string? Cap = version.TimeCapSeconds is { } c ? Text(c / 60) : null;
        public string? IntervalSeconds = version.IntervalSeconds is { } i ? Text(i) : null;
        public string? IntervalCount = version.IntervalCount is { } n ? Text(n) : null;
        public string? Times;
        public List<DraftLine> Lines = [.. version.Lines.Select(l => new DraftLine(
            l.Movement,
            [.. l.Reps.Select(r => r is { } reps ? Text(reps) : null)],
            l.Load is { } load ? [("kg", load.For(form).ToString(French))] : [.. l.Quantities.Select(q => (Quantity.Code(q.Unit), q.Value.ToString(French)))]))];

        private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

        public SessionPart Part()
        {
            LineFields[] lines = [.. Lines.Select(l => MadeUp.Line(l.Name, l.Reps[0], [.. l.Of(0)]) with
            {
                MoreSets = [.. l.Reps.Skip(1).Select((r, i) => MadeUp.Set(r, [.. l.Of(i + 1)]))],
            })];
            var fields = benchmark.Type switch
            {
                PartType.Amrap => MadeUp.Amrap(Duration!, "5", "0", lines),
                PartType.Emom => MadeUp.Emom(IntervalSeconds!, IntervalCount!, "100", lines),
                _ => MadeUp.ForTime(Cap, "4:31", lines),
            };
            return BenchmarkPrescriptions.Part(fields with { Description = Description, Times = Times });
        }

        private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A line of a draft: every set has the quantities of the line, unless <see cref="SetQuantities"/> says otherwise.</summary>
    private sealed class DraftLine(string name, List<string?> reps, List<(string Unit, string Value)> quantities)
    {
        public string Name { get; set; } = name;

        public List<string?> Reps { get; set; } = reps;

        public List<(string Unit, string Value)> Quantities { get; } = quantities;

        public Dictionary<int, List<(string Unit, string Value)>> SetQuantities { get; } = [];

        public List<(string Unit, string Value)> Of(int set) => SetQuantities.GetValueOrDefault(set, Quantities);
    }
}
