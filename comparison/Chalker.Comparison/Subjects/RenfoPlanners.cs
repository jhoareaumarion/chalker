using System.Globalization;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The Renfo proposed for skills or for lifts, its loads and its draws: <see cref="RenfoPlanner"/>. Each case names the
/// <c>rule</c> it runs. Prescriptions, and long lists of loads, are written as a text to keep the file small.
/// </summary>
internal sealed class RenfoPlanners : Subject
{
    /// <summary>
    /// How many athletes are drawn. To compare many more, give CHALKER_ATHLETES when writing the cases and running the
    /// tests of the app, and do not commit that file.
    /// </summary>
    private const int Athletes = 60;

    /// <summary>
    /// Found among thousands: a movement shares its muscle rather than taking a third part, and one leaves room for the
    /// next skill when another has nothing here.
    /// </summary>
    private static readonly int[] Rare = [126, 4677];

    private static readonly MovementCatalogue Movements = MadeUp.Movements;

    private static readonly SkillCatalogue Tree = MadeUp.Skills;

    private static readonly IReadOnlyList<SeedMovement> OfferedLifts = [.. Movements.All.Where(m => m.IsLift && m.SupportedBy.Count > 0)];

    private static readonly TrainingArea Garage = new("garage", "Garage", ["barbell", "box", "pull-up-bar"], MaxBarbellKg: 80);

    private static readonly RenfoType[] AllTypes = [RenfoType.Base, RenfoType.Strength, RenfoType.Transfer];

    protected override IEnumerable<Case> Cases()
    {
        yield return new("Constants and references", new { rule = "constants" }, () => new
        {
            limits = new[]
            {
                RenfoPlanner.MaxSkillsets, RenfoPlanner.MaxSkillsPerSkillset, RenfoPlanner.MaxMovements, RenfoPlanner.MaxLifts, RenfoPlanner.LiftCapMinutes,
                RenfoPlanner.MaxLoadedInTransfer, RenfoPlanner.MaxBlocks, RenfoPlanner.MaxBlocksPerMuscle, RenfoPlanner.MaxSeconds,
            },
            bells = RenfoPlanner.BellReferences,
            barbells = RenfoPlanner.BarbellReferences.ToDictionary(r => r.Key, r => new { lift = r.Value.Lift, share = r.Value.Share }),
            holds = RenfoPlanner.HoldEstimates.ToDictionary(r => r.Key, r => new { from = r.Value.From, ratio = r.Value.Ratio }),
            held = Movements.All.Where(RenfoPlanner.IsHeld).Select(m => m.Name),
            canTransfer = Tree.All.Where(RenfoPlanner.CanTransfer).Select(s => s.Key),
            warmupSets = Enumerable.Range(0, 16).Select(RenfoPlanner.WarmupSets),
        });

        // One 1RM for every lift: none, too light for a bell, on each side of the heaviest bell, too heavy.
        foreach (var kg in new[] { 0m, 15m, 20m, 26.4m, 58m, 58.9m, 66.1m, 66.2m, 83.6m, 83.7m, 94.1m, 100m, 105.8m, 106m, 132.3m, 132.4m, 200m })
        {
            var maxes = Same(kg);
            yield return new($"Every movement and skill, 1RM of {Text(kg)} kg", new { rule = "prescriptions", maxes }, () => new
            {
                movements = AllTypes.Select(type => string.Concat(Movements.All.Select(m => Short(RenfoPlanner.PrescriptionOf(m, type, maxes))))),
                strong = string.Concat(Movements.All.Select(m => RenfoPlanner.CanTakeStrength(m, maxes) ? 1 : 0)),
                skills = string.Concat(Tree.All.Select(s => RenfoPlanner.CanTakeStrength(s, Movements, maxes) ? 1 : 0)),
            });
        }

        foreach (var movement in RenfoPlanner.BellReferences.Keys)
        {
            // 1RMs by half a kilo: where a bell is too light, then heavy enough, then too heavy.
            var key = Movement.KeyOf(RenfoPlanner.BellReferences[movement].Lift);
            yield return new($"Strength with {movement}", new { rule = "strong", movement, lift = key, loads = Sweep }, () =>
                string.Concat(Sweep.Loads().Select(kg => RenfoPlanner.CanTakeStrength(Seed(movement), new Dictionary<string, decimal> { [key] = kg }) ? 1 : 0)));
        }

        foreach (var (name, prescription) in Prescriptions)
        {
            yield return new($"Loads, {name}", new { rule = "loads", prescription, loads = Sweep, odd = Odd }, () =>
            {
                List<decimal> all = [.. Sweep.Loads(), .. Odd];
                return new
                {
                    load = Joined(all.Select(kg => (decimal?)RenfoPlanner.Load(kg, prescription))),
                    barbell = Shares.Select(share => Joined(all.Select(kg => (decimal?)RenfoPlanner.BarbellLoad(kg, share, prescription)))),
                    bells = new[] { StandardKind.Dumbbell, StandardKind.Kettlebell }.Select(kind =>
                        BellShares.Select(share => Joined(all.Select(kg => RenfoPlanner.BellLoad(kg, new BellReference("Bench press", share), kind, prescription))))),
                };
            });
        }

        // The Olympic lifts and the jerks are dropped, the others are not.
        foreach (var (lift, bar) in new[] { ("Deadlift", 20m), ("Deadlift", 15m), ("Clean", 20m), ("Snatch", 15m) })
        {
            yield return new($"The Force part of {lift} from 1RMs, a bar of {Text(bar)} kg", new { rule = "liftParts", lift, bar, loads = Sweep, odd = Odd }, () =>
                Sweep.Loads().Concat(Odd).Select(kg => RenfoPlanner.LiftPartOf(Seed(lift), kg, bar)).Select(p => Joined(p.Sets.Select(s => (decimal?)s.LoadKg).Take(3))));
            yield return new($"The Force part of {lift}, a bar of {Text(bar)} kg", new { rule = "liftPart", lift, max = 101.25m, bar }, () => RenfoPlanner.LiftPartOf(Seed(lift), 101.25m, bar));
        }

        yield return new("The prescription of each practice", new { rule = "practicePrescriptions", kinds = Enum.GetValues<PracticeKind>(), best = 12 }, () =>
            Enum.GetValues<PracticeKind>().Select(kind => Enumerable.Range(0, 13).Select(best => Text(RenfoPlanner.PracticePrescription(kind, best)))));
        foreach (var skill in Tree.All)
        {
            // Not done, then each level; anywhere, then at home, where some practices cannot be done.
            var home = MadeUp.Places.FindArea("home")!;
            yield return new($"The practice of {skill.Key}", new { rule = "practice", skill = skill.Key, area = home }, () => skill.Levels.Prepend(0).Select(level =>
            {
                var progress = Tree.Progress(level == 0 ? [] : new Dictionary<string, int> { [skill.Key] = level });
                return new[]
                {
                    Text(RenfoPlanner.PracticeOf(skill, progress, Movements)),
                    Text(RenfoPlanner.PracticeOf(skill, progress, Movements, m => home.Allows(m))),
                };
            }));
        }

        foreach (var (name, keys, levels) in new (string, string[], Dictionary<string, int>)[]
        {
            ("one", ["ring-row"], []),
            ("none", [], []),
            ("unknown", ["ring-row", "unknown"], []),
            ("the same twice", ["ring-row", "ring-row"], []),
            ("practised in transfer", ["strict-pull-up"], new() { ["strict-pull-up"] = 2 }),
            ("not in tree order", ["knee-push-up", "ring-row"], []),
            ("three in a skillset", ["ring-row", "box-pull-up", "kipping-pull-up"], new() { ["ring-row"] = 1, ["box-pull-up"] = 1, ["kipping-pull-up"] = 1 }),
            ("two in two skillsets", ["ring-row", "box-pull-up", "knee-push-up", "push-up"], new() { ["ring-row"] = 1, ["box-pull-up"] = 1, ["push-up"] = 1 }),
            ("three skillsets", ["ring-row", "rope-foot-lock", "knee-push-up"], []),
            ("locked", ["kipping-pull-up"], []),
            ("achieved", ["ring-row"], new() { ["ring-row"] = 10 }),
            ("without Renfo", ["air-squat"], []),
        })
        {
            yield return new($"Chosen skills: {name}", new { rule = "choose", keys, levels }, () => new
            {
                chosen = RenfoPlanner.Choose(keys, Tree, Tree.Progress(levels))?.Select(s => s.Key),
                skillsets = RenfoPlanner.Skillsets(keys, Tree, Movements),
            });
        }

        foreach (var names in new string[][] { [], ["Back squat"], [" back SQUAT "], ["Deadlift", "Back squat"], ["Back squat", "Deadlift", "Bench press"], ["Back squat", "back squat"], ["Romanian deadlift"], ["Wall ball"], ["Back squat", "Nothing such"] })
        {
            yield return new($"Chosen lifts: {string.Join(", ", names)}", new { rule = "chooseLifts", names }, () => RenfoPlanner.ChooseLifts(names, Movements)?.Select(l => l.Name));
        }

        // What a movement works for: listed by the first skill, the second, both, a fallback, none.
        foreach (var second in AllTypes)
        {
            foreach (var first in AllTypes)
            {
                Dictionary<string, RenfoType> types = new() { ["wall-walk"] = first, ["kipping-handstand-push-up"] = second };
                string[] movements = ["Strict press", "Overhead shrug", " push PRESS ", "Back squat", .. Tree.Get("wall-walk").Fallbacks.Select(f => f.Movement)];
                yield return new($"What a movement works for: {first}, then {second}", new { rule = "typeOf", types, movements }, () => movements.Select(m =>
                    new string?[] { null, "Overhead shrug", "Push press", "Bicep curl" }.Select(replaced => RenfoPlanner.TypeOf(m, [.. types.Keys.Select(Tree.Get)], types, replaced))));
            }
        }

        // Each skill by itself, in each type; the 1RMs come from the C# tests.
        foreach (var skill in Tree.All)
        {
            var maxes = Same(100);
            Dictionary<string, int> levels = new() { [skill.Key] = skill.Levels[0] };
            foreach (var type in AllTypes)
            {
                Dictionary<string, RenfoType> types = new() { [skill.Key] = type };
                yield return new($"A Renfo for {skill.Key}, {type}", new { rule = "for", skills = new[] { skill.Key }, types, sameMax = 100m, levels }, () =>
                    Written(RenfoPlanner.For([skill], Movements, types: types, maxes: maxes, progress: Tree.Progress(levels))));
            }
        }

        // Skills together: a variant that one in strength chooses, a practice that two share, a movement of two skillsets.
        foreach (var (name, types) in new (string, Dictionary<string, RenfoType>)[]
        {
            ("the variant of the skill in strength", new() { ["ring-row"] = RenfoType.Base, ["strict-pull-up"] = RenfoType.Strength }),
            ("the same practice for both", new() { ["kipping-pull-up"] = RenfoType.Transfer, ["butterfly-pull-up"] = RenfoType.Transfer }),
        })
        {
            yield return new($"A Renfo for two skills: {name}", new { rule = "for", skills = types.Keys, types, sameMax = 100m, levels = new Dictionary<string, int>() }, () =>
                Written(RenfoPlanner.For([.. types.Keys.Select(Tree.Get)], Movements, types: types, maxes: Same(100), progress: Tree.Progress(new Dictionary<string, int>()))));
        }

        yield return new("The skillset of every movement", new { rule = "choose", keys = Tree.All.Select(s => s.Key), levels = new Dictionary<string, int>() }, () => new
        {
            chosen = (string?)null,
            skillsets = RenfoPlanner.Skillsets([.. Tree.All.Select(s => s.Key)], Tree, Movements),
        });

        // Skills that the tree does not have: the tree says how far the athlete is, the rest is made up.
        var row = Tree.Get("ring-row");
        foreach (var (name, skill, level) in new[]
        {
            ("without regressions, a goal of 5", row with { Regressions = [], Levels = [1, 5] }, 1),
            ("without regressions, a goal of 6", row with { Regressions = [], Levels = [1, 6] }, 1),
            ("without Renfo, but with regressions", row with { NoRenfo = true, Levels = [1, 5, 10] }, 3),
        })
        {
            yield return new($"The type of a skill {name}", new { rule = "proposedType", skill, level }, () => new
            {
                proposed = RenfoPlanner.ProposedType(skill, Tree.Progress(new Dictionary<string, int> { [skill.Key] = level }), Movements, Same(100)),
                transfer = RenfoPlanner.CanTransfer(skill),
            });
        }

        // Every choice of lifts, as the C# tests.
        foreach (var (a, i) in OfferedLifts.Select((lift, i) => (lift, i)))
        {
            string[] others = [.. OfferedLifts.Skip(i + 1).Select(b => b.Name)];
            yield return new($"A Renfo for {a.Name}, alone and with another lift", new { rule = "forLifts", lift = a.Name, others, sameMax = 100m }, () =>
                others.Select(b => new[] { a, Seed(b) }).Prepend([a]).Select(lifts => Written(RenfoPlanner.ForLifts(lifts, Movements, Same(100), Same(100), 20))));
        }

        foreach (var number in Enumerable.Range(1, Count).Union(Rare))
        {
            yield return Athlete(number);
        }
    }

    private static int Count => int.TryParse(Environment.GetEnvironmentVariable("CHALKER_ATHLETES"), NumberStyles.None, CultureInfo.InvariantCulture, out var count) ? count : Athletes;

    /// <summary>An athlete drawn, always the same for a number: what they are offered, a Renfo for skills and one for lifts, and every draw of each.</summary>
    private static Case Athlete(int number)
    {
        var random = new Random(1152 + number);
        T Pick<T>(IReadOnlyList<T> from) => from[random.Next(from.Count)];

        var known = Pick([0.0, 0.3, 0.7, 1.0]);
        // Typed by the half kilo, or converted from 3 or 5 reps with all its decimals.
        decimal Max() => random.Next(4) == 0 ? random.Next(10, 180) * (1 + (Pick([3m, 5m]) / 30)) : random.Next(20, 400) / 2m;
        var maxes = Movements.All.Where(m => m.IsLift && random.NextDouble() < known).ToDictionary(m => Movement.KeyOf(m.Name), _ => Max());

        var trained = Pick([0.1, 0.5, 0.9]);
        var levels = Tree.All.Where(_ => random.NextDouble() < trained).ToDictionary(s => s.Key, s => random.Next(3) == 0 ? Pick(s.Levels) : s.Full);
        var progress = Tree.Progress(levels);

        var area = Pick<TrainingArea?>([null, null, Garage, .. MadeUp.Places.All.SelectMany(p => p.Areas)]);
        var at = area is null ? null : new AreaFilter(area, (m, p) => BarbellKg(m, p, maxes));
        var warmup = Pick([0, RenfoPlanner.WarmupSeconds]);
        var setup = Pick([60, 120, 180, 300]);
        var bar = Pick([15m, 20m]);

        // Up to two skills in up to two skillsets, among those offered.
        List<string> keys = [];
        var offered = Tree.Skillsets.Select(f => RenfoPlanner.Offered(f, progress)).Where(s => s.Count > 0).ToArray();
        random.Shuffle(offered);
        foreach (var skills in offered.Take(random.Next(1, 3)))
        {
            var from = skills.Select(s => s.Key).ToArray();
            random.Shuffle(from);
            keys.AddRange(from.Take(random.Next(1, 3)));
        }

        var asked = keys.Where(_ => random.Next(2) == 0).ToDictionary(k => k, _ => Pick(["base", "strength", "strength", "transfer", "transfer", "Strength"]));
        var lifts = OfferedLifts.Select(l => l.Name).ToArray();
        random.Shuffle(lifts);
        lifts = lifts[..random.Next(1, 3)];
        // Those without a 1RM start from a base.
        var liftMaxes = lifts.ToDictionary(Movement.KeyOf, l => maxes.GetValueOrDefault(Movement.KeyOf(l), 30m));
        // Names already drawn: every other support of what was chosen, or none.
        var again = random.Next(3);

        return new($"Athlete {number}", new { rule = "athlete", maxes, levels, area, warmup, setup, bar, keys, asked, lifts, liftMaxes, again }, () =>
        {
            var chosen = RenfoPlanner.Choose(keys, Tree, progress)!;
            var types = RenfoPlanner.Types(chosen, progress, Movements, maxes, asked);
            var forSkills = RenfoPlanner.For(chosen, Movements, warmup, setup, types, maxes, progress, at);
            var seeds = RenfoPlanner.ChooseLifts(lifts, Movements)!;
            var forLifts = RenfoPlanner.ForLifts(seeds, Movements, maxes, liftMaxes, bar, warmup, setup, at);
            List<string> inSkills = [.. forSkills.Movements];
            List<string> inLifts = [.. forLifts.Movements];
            string[] Drawn(IEnumerable<string> from) => again == 0 ? [] : [.. from.Distinct().Where((_, i) => again == 2 || i % 2 == 0)];
            var drawnForSkills = Drawn(chosen.SelectMany(s => s.SupportedBy.Select(x => x.Movement).Concat(s.Regressions.Select(r => r.Movement))));
            var drawnForLifts = Drawn(seeds.SelectMany(l => l.SupportedBy.Select(x => x.Movement)));
            return new
            {
                offered = Tree.Skillsets.Select(f => string.Join(' ', RenfoPlanner.Offered(f, progress).Select(s => s.Key))),
                chosen = chosen.Select(s => s.Key),
                proposed = RenfoPlanner.Types(chosen, progress, Movements, maxes),
                types,
                skills = Written(forSkills),
                inSkills,
                skillDraws = forSkills.Blocks.SelectMany(b => b.Movements.Select(m =>
                    Written(RenfoPlanner.Alternatives(m, chosen, Tree, Movements, inSkills, drawnForSkills, b.Movements.Count > 1, types, maxes, progress, at)))),
                lifts = Written(forLifts),
                inLifts,
                liftDraws = forLifts.Blocks.SelectMany(b => b.Movements.Select(m =>
                    Written(RenfoPlanner.AlternativesForLifts(m, seeds, Movements, inLifts, drawnForLifts, maxes, b.Movements.Count > 1, at)))),
            };
        });
    }

    /// <summary>The load the area may cap, as the page Plan works it out without a history.</summary>
    private static decimal? BarbellKg(SeedMovement movement, Prescription prescription, Dictionary<string, decimal> maxes) =>
        movement.IsLift ? maxes.TryGetValue(Movement.KeyOf(movement.Name), out var max) ? RenfoPlanner.Load(max, prescription) : null
        : RenfoPlanner.BarbellReferences.TryGetValue(movement.Name, out var barbell) && maxes.TryGetValue(Movement.KeyOf(barbell.Lift), out var reference)
            ? RenfoPlanner.BarbellLoad(reference, barbell.Share, prescription)
            : null;

    private static readonly (string, Prescription)[] Prescriptions =
        [("base", Prescription.Base), ("strength", Prescription.Strength), ("a lift that is dropped", Prescription.DropLift)];

    /// <summary>1RMs by step: many of their loads fall on a half before the rounding.</summary>
    private static readonly Steps Sweep = new(0.5m, 0.5m, 400);

    /// <summary>1RMs with all their decimals, as a conversion gives them, and loads that fall just beside a half.</summary>
    private static readonly decimal[] Odd = [100m / 3, 200m / 3, 7.5m / 0.65m, 62.5m / 0.85m, 87.5m / 0.85m, 8m / 0.26m, 2m / 0.26m, 13.75m / 0.26m, 40m * (1 + (5m / 30)), 70m * (1 + (3m / 30)), 32.499999m, 50.000001m];

    private static readonly decimal[] Shares = [0.65m, 0.9m, 1.05m];

    private static readonly decimal[] BellShares = [0.1m, 0.25m, 0.4m, 0.45m];

    private sealed record Steps(decimal From, decimal Step, int Count)
    {
        public IEnumerable<decimal> Loads() => Enumerable.Range(0, Count).Select(i => From + (i * Step));
    }

    private static Dictionary<string, decimal> Same(decimal kg) =>
        kg == 0 ? [] : Movements.All.Where(m => m.IsLift).ToDictionary(m => Movement.KeyOf(m.Name), _ => kg);

    private static SeedMovement Seed(string name) => Movements.Find(Movement.KeyOf(name))!;

    private static string Text(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Joined(IEnumerable<decimal?> loads) => string.Join(' ', loads.Select(kg => kg is { } value ? Text(value) : "-"));

    private static string Text(Prescription p) =>
        string.Create(CultureInfo.InvariantCulture, $"{p.Sets} x {p.Reps} ({p.MinReps}-{p.MaxReps}) at {p.LoadShare:0.##}, rest {p.RestSeconds}, set {p.SetSeconds}{(p.Superset ? ", superset" : "")}");

    private static char Short(Prescription p) => p == Prescription.Strength ? 'S' : p == Prescription.Power ? 'P' : p == Prescription.Base ? 'B' : '?';

    private static object Written(RenfoProposal proposal) => new
    {
        proposal.Seconds,
        lifts = proposal.Lifts.Select(l => new { l.Lift, max = l.OneRepMaxKg, prescription = Text(l.Prescription), sets = l.Sets.Select(s => $"{s.Reps} x {Text(s.LoadKg)}{(s.IsWarmup ? " warm-up" : "")}") }),
        blocks = proposal.Blocks.Select(b => new { b.Movements, prescription = Text(b.Prescription), b.Practice }),
    };

    private static object Written((IReadOnlyList<string> Names, bool Restarted) draw) => new { draw.Names, draw.Restarted };

    private static string? Text((string Movement, Practice Practice, Prescription Prescription)? found) =>
        found is var (movement, practice, prescription) ? $"{movement}, {practice.SkillKey} {practice.Kind} {practice.Instruction ?? "-"}: {Text(prescription)}" : null;
}
