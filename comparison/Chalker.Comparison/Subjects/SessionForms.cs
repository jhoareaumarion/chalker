using Chalker.Domain;
using Chalker.Web.Pages.Sessions;
using static Chalker.Comparison.MadeUp;

namespace Chalker.Comparison.Subjects;

/// <summary>A part as the form of a session holds it: from a saved part or a benchmark, changed line by line, and as it is checked.</summary>
internal sealed class SessionForms : Subject
{
    private static readonly DateTime At = new(2026, 12, 12, 18, 30, 0);

    private static readonly MovementChoices Choices = new(AllMovements, Movements);

    private static readonly bool[] Planning = [true, false];

    /// <summary>The values of an athlete, one of them off the list.</summary>
    private static readonly Dictionary<StandardKind, decimal> Defaults = new() { [StandardKind.Box] = 50, [StandardKind.Dumbbell] = 22.5m, [StandardKind.Kettlebell] = 18 };

    protected override IEnumerable<Case> Cases() => [.. Saved(), .. Benchmarked(), .. Changed(), .. Said(), .. Fields()];

    private static Movement Of(string name) => MadeUp.Movement(name);

    private static MovementChoice Choice(string name) => Choices.Find(Of(name).Id.ToString())!;

    /// <summary>What the app has of a form. The rest is what the page of the site shows, or the fields of older pages.</summary>
    internal static object Shown(PartForm form) => new
    {
        form.Type,
        form.Description,
        form.Times,
        form.SoleRounds,
        form.FirstPrSearch,
        form.Warmup,
        form.SourceText,
        form.SourceType,
        form.BenchmarkKey,
        form.BenchmarkVersion,
        form.Rest,
        form.DurationMin,
        form.Rounds,
        form.ExtraReps,
        form.LastRound,
        form.LastRoundState,
        form.CapMin,
        form.Outcome,
        form.TimeMin,
        form.TimeSec,
        form.RepsMissing,
        form.RepsAtCap,
        form.IntervalSeconds,
        form.IntervalCount,
        form.TotalReps,
        lifts = form.LiftList(),
        form.ForceCapMin,
        form.Sets,
        form.Movements,
        form.BuyIn,
        form.Intervals,
        form.BlockRounds,
        form.BlockOf,
        form.Reps,
        form.Qty,
        form.MoreSets,
        form.Note,
    };

    private static object Checked(PartForm form)
    {
        var view = new PartFormView(form, 0, 1, [], Choices);
        return new
        {
            fields = form.ToFields(Choices),
            rounds = form.SetRounds(Choices),
            tiles = form.Movements.Select((_, i) => form.TileOf(i, Choices)).Select(t => new { t.Count, t.Unit }),
            sum = view.Sum,
            holds = form.Movements.Select((_, i) => Planning.Select(planning => (view with { Planning = planning }).IsLoadedHold(i))),
            blocks = form.Movements.Select((_, i) => form.BlockAt(i)),
            times = form.TimesValue,
        };
    }

    private static IEnumerable<Case> Saved() =>
        from s in Sessions().Concat(MoreSessions())
        from part in s.Session.Parts
        select new Case($"Saved: {s.Name}, part {part.Position + 1}", new { part }, () => new
        {
            form = Shown(PartForm.From(part)),
            copy = Shown(PartForm.CopyOf(part)),
            @checked = Checked(PartForm.From(part)),
        });

    internal static IEnumerable<(string Name, Session Session)> MoreSessions() => [("Lines of every kind", Plan(At, [.. More()]))];

    /// <summary>What the ready-made sessions do not have.</summary>
    private static IEnumerable<PartFields> More()
    {
        var carry = new LineFields(Of("Farmer carry").Id);
        yield return Renfo("2", carry, Line("Front rack hold", null) with { MoreSets = [new(), new()] }, Line("Overhead hold", null) with { Warmup = true, MoreSets = [new()] }, Line("Plank", null) with { Warmup = true });
        yield return Renfo("2", carry) with { Warmup = true };
        yield return Renfo("1", new LineFields(Of("DB Row").Id, "8", [new("kg", "22,5", Pair: true), new("s", "30")], MoreSets: [new("6", [new("s", "20"), new("kg", "18", Pair: true)]), new("5", [new("s", "10")]), new("4")]));
        yield return Renfo("1", new LineFields(Of("DB Row").Id, "8", MoreSets: [new("6", [new("kg", "18", Pair: true)], Warmup: true), new("5")]), carry with { Quantities = [new("s", "30")] });
        yield return ForTime("12", null, new LineFields(Of("DB Row").Id, "8", [new("s", "30"), new("kg", "22,25", Pair: true)], MoreSets: [new("6", [new("s", "20"), new("kg", "18")])]), Line("Box jump", "8", ("cm", "55"))) with { Description = "Au tableau", SourceText = "Au tableau\nblanc" };
        yield return ForTime("12", null, Line("Burpee", "8") with { Warmup = true }, new LineFields(Of("DB Row").Id, "8", MoreSets: [new("6", [new("kg", "18", Pair: true)])]));
        yield return Amrap("12", null, null, Line("Run", null, ("m", "400")) with { BuyIn = true }, Line("Burpee", "10"));
    }

    private static IEnumerable<Case> Benchmarked()
    {
        foreach (var benchmark in Benchmarks.All)
        {
            foreach (var version in benchmark.Versions)
            {
                foreach (var loads in Enum.GetValues<Sex>().Where(s => s == Sex.Men || version.Lines.Any(l => l.Load is not null)))
                {
                    yield return new($"Benchmark: {benchmark.Key}, {version.Level}, {loads}", new { benchmark = benchmark.Key, level = version.Level, loads }, () => new { form = Shown(PartForm.ForBenchmark(benchmark, version, loads, Choices)) });
                }
            }
        }

        // A movement that the catalogue of the athlete does not have.
        var fran = Benchmarks.Find("fran")!;
        var fewer = new MovementChoices(AllMovements.Where(m => m.Name != "Thruster"), Movements);
        yield return new("Benchmark: a movement is missing", new { benchmark = fran.Key, level = BenchmarkLevel.Rx, loads = Sex.Men, without = "Thruster" }, () => new { form = Shown(PartForm.ForBenchmark(fran, fran.Version(BenchmarkLevel.Rx), Sex.Men, fewer)) });
    }

    private static PartForm Form(string type, params string[] movements) => new()
    {
        Type = type,
        Movements = [.. movements.Select(m => m == "?" ? "unknown" : Of(m).Id.ToString())],
        Reps = [.. movements.Select(_ => (string?)"8")],
    };

    private static PartForm With(PartForm form, Action<PartForm> change)
    {
        change(form);
        return form;
    }

    /// <summary>Three sets a line, the first with a quantity.</summary>
    private static PartForm Typed(string type, params string[] movements) => With(Form(type, movements), form =>
    {
        form.Qty = [.. movements.Select((_, line) => new QuantityForm { Line = line, Unit = "kg", Value = "20", Pair = true, Original = "18", Warmup = line == 0, ExtraUnit = "s", ExtraValue = "30", ExtraPair = true })];
        form.MoreSets = [.. movements.SelectMany((_, line) => new[]
        {
            new LineSetForm { Line = line, Reps = "6", Unit = "kg", Value = "25", Pair = true, Original = "24", Warmup = true, ExtraUnit = "s", ExtraValue = "20", ExtraPair = true },
            new LineSetForm { Line = line, SharedUnit = true, Unit = "m", Value = "" },
        })];
    });

    private static IEnumerable<Case> Changed()
    {
        // A line added.
        foreach (var (name, form, movement, reps, load) in new (string, Func<PartForm>, string, int[]?, decimal?)[]
        {
            ("alone", () => new() { Type = "amrap" }, "Burpee", null, null),
            ("with reps and a load", () => Typed("amrap", "DB Row"), "Thruster", [21, 15, 9], 43),
            ("a load that is not valid", () => Typed("amrap", "DB Row"), "Thruster", [5, 3], 500.5m),
            ("a load of 0", () => Typed("amrap", "DB Row"), "Thruster", [5], 0),
            ("a load rounded", () => Typed("amrap", "DB Row"), "DB Row", [5], 22.125m),
            ("a load on a movement without one", () => Typed("amrap", "DB Row"), "Burpee", [5], 20),
            ("a load on a box", () => Typed("amrap", "DB Row"), "Box jump", [5], 20),
            ("reps out of their bounds", () => Typed("amrap", "DB Row"), "Burpee", [0, 1, 999, 1000], null),
            ("more sets than a line has", () => Typed("amrap", "DB Row"), "Burpee", [.. Enumerable.Range(1, 25)], null),
            ("a rest", () => Typed("amrap", "DB Row"), "Rest", [5], null),
            ("to fourteen lines", () => Form("amrap", [.. Enumerable.Repeat("Burpee", 14)]), "Burpee", null, null),
            ("to fifteen lines", () => Form("amrap", [.. Enumerable.Repeat("Burpee", 15)]), "Burpee", null, null),
        })
        {
            var made = form();
            yield return new($"Line added: {name}", new { rule = "addLine", form = Shown(made), movement = Of(movement).Id, reps, load }, () => new { form = made.AddLine(Choice(movement), reps, load) ? Shown(made) : null });
        }

        // One quantity per line.
        string[] every = ["DB Row", "Box jump", "Row erg", "Plank", "Rest", "Burpee", "KB swing", "Back squat", "Run", "Zercher carry", "?"];
        foreach (var (name, form) in new (string, PartForm)[]
        {
            ("none typed", Form("amrap", every)),
            ("none typed, in turn", With(Form("emom", every), f => f.Intervals = [.. every.Select((_, line) => new LineIntervalForm { Line = line, Value = "1:00" })])),
            ("typed", Typed("amrap", every)),
            ("two on a line", With(Typed("amrap", "DB Row"), f => f.Qty.Add(new() { Line = 0, Unit = "m", Value = "5" }))),
            ("sets without a quantity before them, in any order", With(Form("amrap", "Burpee", "DB Row", "Row erg"), f => f.MoreSets = [new() { Line = 2, Reps = "5" }, new() { Line = 1, Reps = "5" }, new() { Line = 1, Reps = "4", Unit = "cm" }, new() { Line = 7 }, new() { Line = -1 }])),
            ("fewer reps than lines", With(Form("amrap", "Burpee", "DB Row"), f => (f.Reps, f.LastRound) = ([], ["1"]))),
            ("more reps than lines", With(Form("amrap", "Burpee"), f => (f.Reps, f.LastRound) = (["1", "2"], ["1", "2"]))),
        })
        {
            yield return new($"One quantity a line: {name}", new { rule = "oneQuantity", form = Shown(form), defaults = Defaults }, () =>
            {
                form.OneQuantityPerLine(Choices, kind => Defaults[kind]);
                return new { form = Shown(form) };
            });
        }

        // A line whose movement is replaced, or set again.
        string[] kinds = ["DB Row", "Burpee", "Row erg", "Plank", "Rest", "Box jump", "Strict pull-up"];
        foreach (var from in kinds.Append("?"))
        {
            foreach (var to in kinds)
            {
                foreach (var typed in new[] { true, false })
                {
                    var form = typed ? Typed("accessory", "Run", from) : With(Typed("accessory", "Run", from), f =>
                    {
                        f.Qty.ForEach(q => q.Value = " ");
                        f.MoreSets.ForEach(s => s.Value = null);
                    });
                    yield return new($"Replaced: {from} by {to}{(typed ? "" : ", no value")}", new { rule = "replace", form = Shown(form), line = 1, movement = Of(to).Id, defaults = Defaults }, () =>
                    {
                        form.Replacing = 1;
                        form.Replace(Choice(to), Choices, kind => Defaults[kind]);
                        return new { form = Shown(form) };
                    });
                }
            }
        }

        foreach (var (name, line, values) in new (string, int, string?[])[] { ("a line before the first", -1, ["5"]), ("a line after the last", 2, ["5"]), ("only a further set has a value", 1, ["", "5"]) })
        {
            var form = With(Typed("accessory", "Run", "Burpee"), f =>
            {
                f.Qty.ForEach(q => q.Value = values[0]);
                f.MoreSets.ForEach(s => s.Value = values[^1]);
            });
            yield return new($"Replaced: {name}", new { rule = "replace", form = Shown(form), line, movement = Of("DB Row").Id, defaults = Defaults }, () =>
            {
                form.Replacing = line;
                form.Replace(Choice("DB Row"), Choices, kind => Defaults[kind]);
                return new { form = Shown(form) };
            });
        }

        foreach (var to in kinds)
        {
            foreach (var (reps, load) in new (string?, (string Unit, string Value, bool Pair)?)[] { ("12", null), (null, null), ("12", ("kg", "30", true)) })
            {
                var form = With(Typed("accessory", "Run", "Burpee"), f => (f.Reps[1], f.Qty[1].Warmup) = (reps is null ? "3" : null, true));
                yield return new($"Set again: {to}, reps {reps ?? "none"}, {(load is null ? "no load" : "a load")}", new { rule = "reset", form = Shown(form), line = 1, movement = Of(to).Id, reps, load = load is { } l ? new { l.Unit, l.Value, l.Pair } : null, defaults = Defaults }, () =>
                {
                    form.Reset(1, Choice(to), reps, load, kind => Defaults[kind]);
                    return new { form = Shown(form) };
                });
            }
        }

        var shared = With(Typed("accessory", "DB Row", "Burpee"), f =>
        {
            f.Qty.RemoveAt(1);
            f.Qty[0].Unit = "cm";
        });
        yield return new("Units shared", new { rule = "shareUnits", form = Shown(shared) }, () =>
        {
            shared.ShareUnits();
            return new { form = Shown(shared) };
        });

        foreach (var extraReps in (int[])[0, 12, 34, 35, -1])
        {
            var form = With(Form("amrap", "Burpee", "?", "Rest", "Air squat", "Push-up"), f => (f.Reps, f.LastRound) = (["10", "9", "1:00", "15", "10"], ["1"]));
            yield return new($"Last round spread: {extraReps}", new { rule = "spread", form = Shown(form), extraReps }, () =>
            {
                form.SpreadLastRound(extraReps, Choices);
                return new { form = Shown(form) };
            });
        }
    }

    /// <summary>Forms as typed, and what is checked of them.</summary>
    private static IEnumerable<Case> Said()
    {
        foreach (var (name, form) in Typed())
        {
            yield return new("Checked: " + name, new { form = Shown(form) }, () => new { @checked = Checked(form), marked = form.MarkedBenchmark(Benchmarks)?.Key });
        }
    }

    private static IEnumerable<(string Name, PartForm Form)> Typed()
    {
        string[] every = ["DB Row", "Box jump", "Row erg", "Plank", "Rest", "Burpee", "Strict pull-up", "Farmer carry", "Zercher carry", "?"];
        yield return ("a new part", new());
        foreach (var (type, _) in PartForm.Types.Select(t => (t.Value, t.Type)))
        {
            yield return ($"{type}, every line", With(Typed(type, every), f =>
            {
                f.BuyIn = [0, 1];
                f.Intervals = [new() { Line = 0, Value = "0:30" }, new() { Line = 0, Value = "9" }, new() { Line = 2 }];
                f.BlockRounds = ["2", "3", "4"];
                f.BlockOf = [0, 1];
                f.LastRound = ["1", "2"];
                (f.CapMin, f.ForceCapMin) = ("10", "20");
            }));
            yield return ($"{type}, sole rounds", With(Form(type, "Burpee"), f => f.SoleRounds = "5"));
            yield return ($"{type}, an attempt of Fran", With(Form(type), f => (f.BenchmarkKey, f.BenchmarkVersion) = ("fran", "rx")));
        }

        yield return ("sole rounds beside blocks", With(Form("for_time", "Burpee"), f => (f.SoleRounds, f.BlockRounds) = ("5", ["2"])));
        yield return ("blank sole rounds", With(Form("for_time", "Burpee"), f => f.SoleRounds = " "));
        yield return ("an attempt of an unknown version", With(Form("for_time"), f => (f.BenchmarkKey, f.BenchmarkVersion) = ("fran", "x")));
        yield return ("an attempt of an unknown benchmark", With(Form("for_time"), f => (f.BenchmarkKey, f.BenchmarkVersion) = ("x", "rx")));
        yield return ("a photo, still of its type", With(Form("amrap"), f => (f.SourceText, f.SourceType) = ("Tableau", "amrap")));
        yield return ("a photo, of another type since", With(Form("amrap"), f => (f.SourceText, f.SourceType) = ("Tableau", "emom")));
        yield return ("a photo without its type", With(Form("amrap"), f => f.SourceText = "Tableau"));
        foreach (var state in (string?[])[null, "full", "partial", "total"])
        {
            yield return ($"the last round, {state ?? "not said"}", With(Form("amrap", "Burpee"), f => f.LastRoundState = state));
        }

        foreach (var times in (string?[])[null, "", "0", "1", "10", "11", " 2", "x", "002"])
        {
            yield return ($"times \"{times}\"{(times is null ? ", null" : "")}", With(Form("amrap", "Burpee"), f => f.Times = times));
        }

        foreach (var reserve in (string?[])[null, "", "0", "5", "7", "-1", "x"])
        {
            yield return ($"Force, in reserve \"{reserve}\"{(reserve is null ? ", null" : "")}", With(Form("strength"), f => (f.Lifts, f.Sets) = ([Lift("Clean").Id.ToString(), Of("Burpee").Id.ToString(), "x", null], [new() { Reps = "3", Load = "60", Lift = 1, Failed = true, Warmup = true, Percent = "80", Reserve = reserve }])));
        }

        // The values a standard quantity takes, with the one it was saved with.
        foreach (var original in (string?[])[null, "", "22,5", "22.50", "18", "18,25", ",5", "5,", ",", "1,2,3", " 18", "-18", "+18", "x", "1 000"])
        {
            yield return ($"a value saved as \"{original}\"{(original is null ? ", null" : "")}", With(Typed("amrap", "DB Row"), f =>
            {
                f.Qty[0].Original = original;
                f.MoreSets.Clear();
            }));
        }

        // The two quantities of a set.
        foreach (var movement in (string[])["Strict pull-up", "KB swing", "Thruster"])
        {
            foreach (var type in (string[])["accessory", "amrap"])
            {
                foreach (var (unit, value, extraUnit, extraValue) in new[] { ("s", "30", "kg", "20"), ("kg", "20", "s", "30"), ("kg", "20", "", "30"), ("kg", " ", "s", "30"), ("kg", "20", "s", " "), ("m", "20", "kg", "30"), (null, "20", null, null) })
                {
                    yield return ($"{movement} in {type}, {value} {unit ?? "no unit"} and {extraValue} {extraUnit}", With(Form(type, movement), f => f.Qty = [new() { Line = 0, Unit = unit, Value = value, Pair = true, ExtraUnit = extraUnit, ExtraValue = extraValue, ExtraPair = true }]));
                }
            }
        }

        // A loaded hold asks for its load alone.
        foreach (var (name, change) in new (string, Action<PartForm>)[]
        {
            ("in kg", _ => { }),
            ("as a warm-up", f => f.Warmup = true),
            ("a set in metres", f => f.MoreSets.Add(new() { Line = 0, Unit = "m" })),
            ("a set in kg", f => f.MoreSets.Add(new() { Line = 0, Unit = "kg" })),
            ("without a quantity", f => f.Qty.Clear()),
        })
        {
            yield return ($"a loaded hold, {name}", With(With(Form("accessory", "Farmer carry"), f => f.Qty = [new() { Line = 0, Unit = "kg" }]), change));
        }

        yield return ("a further set with a quantity, the first without", With(Form("accessory", "DB Row"), f => f.MoreSets = [new() { Line = 0, Reps = "7", Unit = "kg", Value = "20", Warmup = true }]));
        yield return ("rounds made by the sets", With(Form("amrap", "Burpee", "?", "Air squat"), f => f.MoreSets = [new() { Line = 0, Reps = "7" }, new() { Line = 2, Reps = "9" }, new() { Line = 2, Reps = "8" }]));
    }

    private static IEnumerable<Case> Fields()
    {
        foreach (var code in Enum.GetValues<SessionError>())
        {
            yield return new($"Field of {code}", new { code }, () => new
            {
                fields = new FormError[]
                {
                    new(0, code), new(0, code, Set: 1), new(0, code, Line: 2), new(0, code, Set: 1, Line: 2), new(0, code, Line: 2, Quantity: 0), new(0, code, Set: 1, Line: 2, Quantity: 1),
                    new(0, code, Lift: 0), new(0, code, Lift: 1), new(0, code, Block: 0), new(0, code, Block: 2, Lift: 1),
                }.Select(e => new { error = e, field = PartFormView.FieldOf(e) }),
            });
        }

        FormError[] errors = [new(0, SessionError.DurationRequired), new(0, SessionError.RoundsInvalid), new(0, SessionError.ScoreRequired)];
        yield return new("The first error of a field", new { errors, asked = (string[])["rounds", "dur-min", "desc"] }, () =>
        {
            var view = new PartFormView(new(), 0, 1, errors, Choices);
            return new { found = ((string[])["rounds", "dur-min", "desc"]).Select(view.ErrorFor) };
        });
        yield return new("What the form offers and starts with", new { }, () => new
        {
            types = PartForm.Types.Select(t => t.Type),
            offered = PartForm.Offered(PartType.Amrap).Select(t => t.Type),
            offeredToARest = PartForm.Offered(PartType.Rest).Select(t => t.Type),
            offeredToNone = PartForm.Offered(null).Select(t => t.Type),
            start = Shown(new PartForm()),
            PartForm.DefaultReps,
            PartForm.DefaultCalories,
            defaults = Enum.GetValues<StandardKind>().Select(kind => new { kind, value = new PartFormView(new(), 0, 1, [], Choices).DefaultFor(kind) }),
        });
    }
}
