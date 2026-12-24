using System.Globalization;
using System.Reflection;
using Chalker.Domain;
using Chalker.Web.Operations;
using Chalker.Web.Pages.Sessions;
using static Chalker.Comparison.MadeUp;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// What the page of a proposed Renfo works out by itself: the load of every movement, where that of a hold comes from, its
/// warm-up, its practices, what its parts say, and what a draw may offer. The page reads the rest from the database as it
/// goes: putting the parts together and changing a line are in the unit tests of the app.
/// The site reads a barbell load of 52,5 kg as 525 when an area limits it, and the app does not (#1117): such a load is
/// written « half », and an athlete it keeps from a movement is left out.
/// </summary>
internal sealed class Plans : Subject
{
    /// <summary>
    /// How many athletes are drawn. To compare many more, give CHALKER_ATHLETES when writing the cases and running the
    /// tests of the app, and do not commit that file.
    /// </summary>
    private const int Athletes = 30;

    public static readonly DateTime Now = new(2026, 12, 14, 18, 0, 0);

    public static readonly MovementChoices Choices = new(AllMovements, Movements);

    private static readonly Prescription[] Prescriptions = [Prescription.Base, Prescription.Strength, Prescription.Power];

    private static readonly SeedMovement[] OfferedLifts = [.. Movements.All.Where(m => m.IsLift && m.SupportedBy.Count > 0)];

    protected override IEnumerable<Case> Cases()
    {
        var count = int.TryParse(Environment.GetEnvironmentVariable("CHALKER_ATHLETES"), NumberStyles.None, CultureInfo.InvariantCulture, out var asked) ? asked : Athletes;
        foreach (var number in Enumerable.Range(1, count))
        {
            var athlete = Draw(number);
            if (!IsMisread(athlete))
            {
                yield return new($"Athlete {number}", athlete, () => Worked(athlete));
            }
        }

        foreach (var (name, records, sex) in new (string, RepMaxRecord[], Sex?)[]
        {
            ("no record", [], null),
            ("no record, a woman", [], Sex.Women),
            ("a deadlift of 100 kg", [Record("Deadlift", 1, 100)], null),
            ("a deadlift from 5 reps", [Record("Deadlift", 5, 100)], null),
            ("a back squat only", [Record("Back squat", 1, 101.25m)], null),
            ("a front squat from 3 reps", [Record("Front squat", 3, 80)], Sex.Men),
            ("a light squat", [Record("Back squat", 1, 20)], null),
            ("a deadlift too heavy for the bells", [Record("Deadlift", 1, 400)], null),
            ("a strict press and a jerk", [Record("Strict press", 1, 60.5m), Record("Push jerk", 1, 90)], null),
        })
        {
            foreach (var bar in new[] { 20, 15 })
            {
                var athlete = new Athlete(["ring-row"], [], [], "mvp-mezzanine", true, new Dictionary<string, int>(), records, [], bar, sex, 120, [], []);
                yield return new($"An athlete with {name}, a bar of {bar} kg", athlete, () => Worked(athlete));
            }
        }
    }

    /// <summary>What a proposal is asked for, and by whom.</summary>
    /// <param name="Drawn">The movements drawn already.</param>
    /// <param name="Extra">Movements that are in the session as well.</param>
    public sealed record Athlete(
        string[] Skills, Dictionary<string, string> Asked, string[] Lifts, string? Area, bool Warmups, Dictionary<string, int> Levels,
        RepMaxRecord[] Records, Session[] History, int BarKg, Sex? Sex, int PartRestSeconds, string[] Drawn, string[] Extra);

    private static RepMaxRecord Record(string lift, int reps, decimal kg) => MadeUp.Record(Lift(lift), reps, kg, new(2026, 12, 1));

    /// <summary>An athlete drawn, always the same for a number.</summary>
    public static Athlete Draw(int number)
    {
        var random = new Random(1080 + number);
        T Pick<T>(IReadOnlyList<T> from) => from[random.Next(from.Count)];

        var known = Pick([0.0, 0.2, 0.6, 1.0]);
        RepMaxRecord[] records = [.. AllMovements.Where(m => m.IsLift && random.NextDouble() < known).SelectMany(m =>
            Enumerable.Range(0, random.Next(1, 3)).Select(_ => MadeUp.Record(m, Pick([1, 3, 5]), random.Next(20, 360) / 2m, new DateOnly(2026, 12, 1).AddDays(-random.Next(60)))))];
        var trained = Pick([0.1, 0.5, 0.9]);
        var levels = MadeUp.Skills.All.Where(_ => random.NextDouble() < trained).ToDictionary(s => s.Key, s => random.Next(3) == 0 ? Pick(s.Levels) : s.Full);
        var progress = MadeUp.Skills.Progress(levels);

        List<string> keys = [];
        var offered = MadeUp.Skills.Skillsets.Select(f => RenfoPlanner.Offered(f, progress)).Where(s => s.Count > 0).ToArray();
        random.Shuffle(offered);
        foreach (var skills in offered.Take(random.Next(1, 3)))
        {
            var from = skills.Select(s => s.Key).ToArray();
            random.Shuffle(from);
            keys.AddRange(from.Take(random.Next(1, 3)));
        }

        var asked = keys.Where(_ => random.Next(2) == 0).ToDictionary(k => k, _ => Pick(["base", "strength", "transfer", "power"]));
        var area = Pick<string?>([null, "home", "mvp-floor", "mvp-mezzanine"]);
        string[] lifts = [.. OfferedLifts.Where(l => area is null || Places.FindArea(area)!.Allows(l)).Select(l => l.Name)];
        random.Shuffle(lifts);
        lifts = random.Next(3) == 0 ? lifts[..Math.Min(lifts.Length, random.Next(1, 3))] : [];

        Session[] history = [.. Enumerable.Range(0, random.Next(4)).Select(i => History(random, Now.AddDays(-3 * (i + 1))))];
        // What the skills list is what a draw would have taken off a part.
        string[] supports = [.. keys.SelectMany(k => MadeUp.Skills.Get(k).SupportedBy.Select(s => s.Movement)), .. lifts.SelectMany(l => Movements.Find(Domain.Movement.KeyOf(l))!.SupportedBy.Select(s => s.Movement))];
        string[] drawn = [.. supports.Distinct().Where(_ => random.Next(3) == 0)];
        return new(lifts.Length > 0 ? [] : [.. keys], lifts.Length > 0 ? [] : asked, lifts, area, random.Next(4) > 0, levels, records, history, Pick([20, 15, 10]), Pick<Sex?>([null, Sex.Women, Sex.Men]), Pick([60, 120, 180, 300]), drawn, random.Next(3) == 0 ? ["Pendlay row", "Bicep curl"] : []);
    }

    /// <summary>A Renfo done from a plan: movements with a load, by reps or held.</summary>
    private static Session History(Random random, DateTime at)
    {
        string[] names = [.. AllMovements.Where(m => Movements.Find(m.NameKey) is { } seed && (seed.IsLift || seed.Implements is { } with && (with.Contains("barbell") || with.Contains("dumbbell") || with.Contains("kettlebell")))).Select(m => m.Name)];
        random.Shuffle(names);
        var parts = names.Take(4).Select(name =>
        {
            var held = RenfoPlanner.IsHeld(Movements.Find(Domain.Movement.KeyOf(name))!);
            var load = random.Next(1, 40) * 2.5m;
            return MadeUp.Renfo("3", new LineFields(MadeUp.Movement(name).Id, held ? null : random.Next(2) == 0 ? "5" : "12", [new("kg", load.ToString(CultureInfo.InvariantCulture), random.Next(4) == 0)]));
        });
        var plan = Plan(at, [.. parts]);
        var more = random.Next(3) - 1;
        var results = SessionRun.Steps(plan).Select((step, i) => (step, i)).Where(s => s.step.Kind != RunStepKind.Rest)
            .ToDictionary(s => s.i, s => new RunResult(s.step.Reps is { } reps ? reps + more : null, s.step.LoadKg, s.step.Reps is null ? 37 + (8 * more) : null));
        SessionRun.Finish(plan, results, at, new(at, TimeSpan.Zero));
        return plan;
    }

    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    /// <summary>The page once it has read its address and the database, as its Open leaves it. It has no database.</summary>
    public static PlanModel Page(Athlete given)
    {
        var settings = new ChalkerSettings(new("https://chalker.example"), null!, null!, TimeZoneInfo.Utc, [], 0) with { WarmupEnabled = given.Warmups };
        var page = new PlanModel(null!, null!, Movements, null!, null!, MadeUp.Skills, settings, SessionTextData.Texts<Web.Resources.Sessions>(), Places, null!, null!, null!, null!);
        void Set(string property, object? value)
        {
            // A private setter is only seen from the class that declares it.
            var type = typeof(PlanModel);
            while (type!.GetProperty(property, Hidden | BindingFlags.DeclaredOnly) is null)
            {
                type = type.BaseType;
            }

            type.GetProperty(property, Hidden | BindingFlags.DeclaredOnly)!.SetValue(page, value);
        }

        void Field(string name, object? value) => typeof(PlanModel).GetField(name, Hidden)!.SetValue(page, value);

        var athlete = Domain.Athlete.FirstSignIn("https://idp.example", "made-up", "Made up", Created);
        SessionTextData.Set(athlete, nameof(Domain.Athlete.BarKg), (short)given.BarKg);
        SessionTextData.Set(athlete, nameof(Domain.Athlete.Sex), given.Sex);
        SessionTextData.Set(athlete, nameof(Domain.Athlete.PartRestSeconds), (short)given.PartRestSeconds);
        Set("Choices", Choices);
        Set("Athlete", athlete);
        Set("LocalNow", Now);

        var progress = MadeUp.Skills.Progress(given.Levels);
        var today = DateOnly.FromDateTime(Now);
        List<Movement> lifts = [.. AllMovements.Where(m => m.IsLift)];
        var maxes = lifts.Select(lift => (lift.NameKey, Max: Domain.OneRepMaxes.Of(lift.Id, given.Records, Movements.RatiosFor(lift, lifts), today)))
            .Where(lift => lift.Max is not null).ToDictionary(lift => lift.NameKey, lift => lift.Max!.LoadKg);
        Field("_movements", AllMovements.ToList());
        Field("_records", given.Records.ToList());
        Field("_history", given.History.ToList());
        Field("_progress", progress);
        Field("_maxes", maxes);
        Set("Area", Places.FindArea(given.Area));

        IReadOnlyList<Skill> skills = given.Skills.Length == 0 ? [] : RenfoPlanner.Choose(given.Skills, MadeUp.Skills, progress)!;
        Set("Skills", skills);
        Set("ProposedTypes", RenfoPlanner.Types(skills, progress, Movements, maxes));
        Set("Types", RenfoPlanner.Types(skills, progress, Movements, maxes, given.Asked));
        PlanModel.LiftPick[] picks = [.. given.Lifts.Select(name =>
        {
            var (lift, seed) = (Lift(name), Movements.Find(Domain.Movement.KeyOf(name))!);
            var max = LiftStart.Of(lift, lifts, given.Records, Movements, today, given.Sex)!;
            var part = RenfoPlanner.LiftPartOf(seed, max.LoadKg, given.BarKg);
            return new PlanModel.LiftPick(lift, seed, max, part, (PrAttempt)Call(page, "Attempt", part, max)!, null);
        })];
        Set("Lifts", picks);
        return page;
    }

    public static object? Call(PlanModel page, string method, params object?[] arguments) =>
        typeof(PlanModel).GetMethods(Hidden).Single(m => m.Name == method && m.GetParameters().Length == arguments.Length && m.GetParameters().Zip(arguments).All(p => p.Second is null || p.First.ParameterType.IsInstanceOfType(p.Second)))
            .Invoke(page, arguments);

    /// <summary>The barbell loads as the area would cap them, « half » for one the site misreads.</summary>
    private static IEnumerable<string> Barbells(PlanModel page) =>
        from movement in AllMovements
        let seed = Movements.Find(movement.NameKey)
        where seed is not null && (seed.IsLift || seed.Implements is not null)
        from prescription in Prescriptions
        let kg = (decimal?)Call(page, "BarbellKg", seed, prescription)
        select kg is not null && Proposed(page, movement, seed, prescription).Contains(',', StringComparison.Ordinal) ? "half" : Number(kg);

    private static string Proposed(PlanModel page, Movement movement, SeedMovement seed, Prescription prescription)
    {
        object Of(string name) => typeof(PlanModel).GetField(name, Hidden)!.GetValue(page)!;
        var (movements, records, history) = (Of("_movements"), Of("_records"), Of("_history"));
        return Text(RenfoPlanner.IsHeld(seed) ? Call(page, "Hold", movement, movements, records, history) : Call(page, "Load", movement, movements, records, history, prescription));
    }

    /// <summary>The area takes a load of this athlete for a heavier one, over its cap.</summary>
    private static bool IsMisread(Athlete given) => Places.FindArea(given.Area)?.MaxBarbellKg is not null && Barbells(Page(given)).Contains("half");

    private static object Worked(Athlete given)
    {
        var page = Page(given);
        T Of<T>(string name) => (T)typeof(PlanModel).GetField(name, Hidden)!.GetValue(page)!;
        var (movements, records, history, maxes) = (Of<List<Movement>>("_movements"), Of<List<RepMaxRecord>>("_records"), Of<List<Session>>("_history"), Of<Dictionary<string, decimal>>("_maxes"));
        var at = (AreaFilter?)typeof(PlanModel).GetProperty("At", Hidden)!.GetValue(page);
        var warmup = given.Warmups ? RenfoPlanner.WarmupSeconds : 0;
        var proposal = page.ForLifts
            ? RenfoPlanner.ForLifts([.. page.Lifts.Select(l => l.Seed)], Movements, maxes, page.Lifts.ToDictionary(l => l.Lift.NameKey, l => l.Max.LoadKg), given.BarKg, warmup, given.PartRestSeconds, at)
            : RenfoPlanner.For(page.Skills, Movements, warmup, given.PartRestSeconds, page.Types, maxes, Of<SkillProgress>("_progress"), at);

        var warmupForm = given.Warmups && proposal.Movements.Any() ? (PartForm)Call(page, "Warmup", proposal)! : null;
        warmupForm?.OneQuantityPerLine(Choices, Domain.Athlete.FirstSignIn("https://idp.example", "made-up", "Made up", Created).DefaultFor);
        var used = movements.Where(m => Movements.Find(m.NameKey) is { } seed && (seed.IsLift || seed.Implements is not null)).ToList();
        string Loads(Movement m) => string.Join(" / ", Prescriptions.Select(p => Text(Call(page, "Load", m, movements, records, history, p))));
        var form = new PartForm { Type = "accessory", Movements = [.. movements.Select(m => m.Id.ToString())] };
        return new
        {
            page.Types,
            page.ProposedTypes,
            maxes,
            loads = string.Join(" | ", used.Select(m => $"{Loads(m)}; {Text(Call(page, "Hold", m, movements, records, history))}")),
            barbells = string.Join(' ', Barbells(page)),
            holds = movements.Select((m, i) => (HoldLoad?)Call(page, "HoldOf", form, i)).OfType<HoldLoad>().Select(h => new { h.Value, h.Estimated, h.Hint }),
            lifts = page.Lifts.Select(l => new { lift = l.Lift.Id, seed = l.Seed.Name, l.Max, l.Attempt }),
            prescriptions = string.Concat(movements.Select(m => Short((Prescription)Call(page, "PrescriptionOf", m.Name, null)!))),
            // As if each took the place of a movement of the first skill.
            replacing = page.Skills.Count == 0 ? null : string.Concat(movements.Select(m => Short((Prescription)Call(page, "PrescriptionOf", m.Name, page.Skills[0].SupportedBy[0].Movement)!))),
            says = proposal.Blocks.Select(b => (string)(b.Practice is { } practice ? Call(page, "PracticeText", practice, b.Prescription) : Call(page, "Target", b.Movements.Select(m => (m, b.Prescription)).ToList()))!),
            warmup = warmupForm is null ? null : new { warmupForm.Description, warmupForm.Movements, warmupForm.Reps, qty = warmupForm.Qty.Select(q => new { q.Line, q.Unit, q.Value }), warmupForm.MoreSets },
            draws = Draws(page, given, proposal),
        };
    }

    /// <summary>What a draw may offer on each line of the parts of the proposal, the movements drawn already being those of the athlete.</summary>
    private static List<object?> Draws(PlanModel page, Athlete given, RenfoProposal proposal)
    {
        PartForm Of(IEnumerable<string> names) => new() { Type = "accessory", Movements = [.. names.Append("Rest").Select(name => Movement(name).Id.ToString())], Drawn = [.. given.Drawn] };
        PartForm[] parts = [.. proposal.Blocks.Select(b => Of(b.Movements))];
        page.Parts = [.. given.Warmups && proposal.Movements.Any() ? [(PartForm)Call(page, "Warmup", proposal)!] : Array.Empty<PartForm>(), .. parts, Of(given.Extra)];
        return [.. parts.SelectMany(part => part.Movements.SkipLast(1).Select(id =>
        {
            var current = Choices.Find(id)!.Name;
            var (names, restarted) = ((IReadOnlyList<string>, bool))Call(page, "Alternatives", part, current)!;
            return names.Count == 0 ? null : (object)new { current, names, restarted = restarted && given.Drawn.Length > 0 };
        }))];
    }

    private static string Text(object? load) => load is ValueTuple<string, string, bool>(var unit, var value, var pair) ? $"{value} {unit}{(pair ? " x 2" : "")}" : "-";

    private static string Number(decimal? kg) => kg?.ToString("0.##", CultureInfo.InvariantCulture) ?? "-";

    private static char Short(Prescription p) => p == Prescription.Strength ? 'S' : p == Prescription.Power ? 'P' : 'B';
}
