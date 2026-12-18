using Chalker.Domain;

namespace Chalker.Domain.Tests;

// #323: the next load from what was lifted.
public sealed class LoadProgressionTests
{
    private static readonly Guid Row = Guid.NewGuid();

    private static readonly Movement Carry = Movement.Seeded("Farmer carry", false, DateTimeOffset.UnixEpoch);

    [Theory]
    [InlineData(15, 45)] // every set at the top of the target
    [InlineData(13, 40)]
    [InlineData(11, 35)] // short of the target
    public void A_barbell_load_moves_by_5_kg_with_the_reps_reached(int reps, double next) =>
        Assert.Equal(((decimal)next, false), LoadProgression.Next([Done(Row, "40", reps)], Row, null, barbell: true, Prescription.Base));

    [Theory]
    [InlineData(15, 15.0)]
    [InlineData(11, 10.0)]
    public void A_bell_load_moves_to_the_next_standard_one(int reps, double next) =>
        Assert.Equal(((decimal)next, true), LoadProgression.Next([Done(Row, "12.5", reps, pair: true)], Row, StandardKind.Dumbbell, barbell: false, Prescription.Base));

    [Fact]
    public void A_barbell_never_goes_under_the_empty_bar() =>
        Assert.Equal((20m, false), LoadProgression.Next([Done(Row, "20", 8)], Row, null, barbell: true, Prescription.Base));

    [Fact]
    public void A_set_skipped_keeps_the_load_even_with_the_others_at_the_top() =>
        Assert.Equal((40m, false), LoadProgression.Next([Done(Row, "40", 15, skipped: 1)], Row, null, barbell: true, Prescription.Base));

    [Fact]
    public void The_most_recent_session_that_tells_of_the_movement_counts()
    {
        var other = Done(Guid.NewGuid(), "90", 15);

        Assert.Equal((40m, false), LoadProgression.Next([other, Done(Row, "40", 12), Done(Row, "60", 12)], Row, null, barbell: true, Prescription.Base));
        Assert.Null(LoadProgression.Next([other], Row, null, barbell: true, Prescription.Base));
    }

    // #357: 3 to 6 reps, the target of strength.
    [Theory]
    [InlineData(6, 75)] // every set at the top of the target
    [InlineData(5, 70)]
    [InlineData(3, 70)] // the bottom of the target is reached
    [InlineData(2, 65)] // short of it
    public void A_load_planned_in_strength_moves_with_the_reps_of_its_own_target(int reps, double next) =>
        Assert.Equal(((decimal)next, false), LoadProgression.Next([Done(Row, "70", reps, planned: 5)], Row, null, barbell: true, Prescription.Strength));

    // #357
    [Fact]
    public void A_set_skipped_in_strength_keeps_the_load() =>
        Assert.Equal((70m, false), LoadProgression.Next([Done(Row, "70", 6, skipped: 1, planned: 5)], Row, null, barbell: true, Prescription.Strength));

    // #357: the reps planned tell the prescription, also when the athlete changed them a little.
    [Theory]
    [InlineData(3, 6, 75)]
    [InlineData(6, 6, 75)]
    [InlineData(6, 2, 65)]
    public void Strength_is_read_from_6_planned_reps_or_fewer(int planned, int reps, double next) =>
        Assert.Equal(((decimal)next, false), LoadProgression.Next([Done(Row, "70", reps, planned: planned)], Row, null, barbell: true, Prescription.Strength));

    // #357: 85 % and 65 % of a 1RM are not on one scale.
    [Fact]
    public void A_movement_planned_with_another_prescription_starts_again_from_its_1RM()
    {
        var strength = Done(Row, "70", 6, planned: 5);
        var inBase = Done(Row, "40", 15);

        Assert.Null(LoadProgression.Next([strength], Row, null, barbell: true, Prescription.Base));
        Assert.Null(LoadProgression.Next([inBase], Row, null, barbell: true, Prescription.Strength));
        // 7 planned reps are over the target of strength: base.
        Assert.Null(LoadProgression.Next([Done(Row, "40", 7, planned: 7)], Row, null, barbell: true, Prescription.Strength));
        // The most recent plan that holds the movement decides, not an older one of the prescription proposed.
        Assert.Null(LoadProgression.Next([strength, inBase], Row, null, barbell: true, Prescription.Base));
        Assert.Equal((45m, false), LoadProgression.Next([inBase, strength], Row, null, barbell: true, Prescription.Base));
    }

    // #357, decided with the owner: a power load is 65 % of the 1RM and does not climb from session to session.
    [Theory]
    [InlineData(3)] // every set at its target of 3
    [InlineData(5)]
    [InlineData(1)]
    public void A_power_movement_keeps_its_load_whatever_the_reps(int reps) =>
        Assert.Equal((50m, false), LoadProgression.Next([Done(Row, "50", reps, planned: 3)], Row, null, barbell: true, Prescription.Power));

    // #358: a hold of 30 s, held for up to 45 s: up when every set reached 45 s, down when one fell under 30 s.
    [Theory]
    [InlineData(45, 45, 45, 45.0)]
    [InlineData(45, 40, 45, 40.0)] // between 30 and 45 s: the load stays
    [InlineData(45, 29, 45, 35.0)]
    [InlineData(45, 45, null, 40.0)] // a set not timed or not done does not step up
    public void A_loaded_hold_moves_with_the_seconds_held(int first, int second, int? third, double next) =>
        Assert.Equal(((decimal)next, false), LoadProgression.Next([Held("40", first, second, third)], Carry.Id, null, barbell: true, Prescription.Base));

    [Fact]
    public void A_loaded_hold_the_run_did_not_time_keeps_its_load() =>
        Assert.Equal((40m, false), LoadProgression.Next([Held("40", null, null, null)], Carry.Id, null, barbell: true, Prescription.Base));

    // #714: planned without its load, a carry is held in each hand at the load chosen in the run, which the next plan follows.
    [Fact]
    public void A_hold_planned_without_a_load_takes_the_one_chosen_in_the_run()
    {
        var now = new DateTime(2026, 12, 14, 18, 0, 0);
        var part = new PartFields(PartType.Accessory, null, Times: "2", Movements: [new LineFields(Carry.Id, null, [])]);
        var plan = Session.Create(SessionInput.Validate(now.AddDays(1), null, [part], now, planned: true).Value!, DateTimeOffset.UnixEpoch);
        typeof(PartMovement).GetProperty(nameof(PartMovement.Movement))!.SetValue(plan.Parts.Single().Lines().Single().Single(), Carry);

        Assert.All(SessionRun.Steps(plan), step => Assert.Equal((RunStepKind.Timed, 30, 45, null, true, true), (step.Kind, step.Seconds!.Value, step.MaxSeconds!.Value, step.LoadKg, step.Loadable, step.Pair)));
        Assert.True(SessionRun.Finish(plan, new Dictionary<int, RunResult> { [0] = new(null, 24m, 40), [1] = new(null, 24m, 40) }, now, DateTimeOffset.UnixEpoch));

        Assert.Equal((24m, true), LoadProgression.Next([plan], Carry.Id, StandardKind.Kettlebell, barbell: false, Prescription.Base));
    }

    // #529, ADR 0046: a support of a Renfo for a lift PR steps as in a Renfo for a skill; the Force part of the lift does not.
    [Fact]
    public void A_movement_done_from_a_plan_for_a_lift_is_followed_as_from_a_plan_for_a_skill()
    {
        var squat = Guid.NewGuid();
        var now = new DateTime(2026, 12, 14, 18, 0, 0);
        var lift = new PartFields(PartType.Strength, null, CapMinutes: "20", Lifts: [squat],
            Sets: [new("5", "52.5", Warmup: true), new("3", "72.5", Warmup: true), new("3", "90"), new("3", "90")]);
        var support = new PartFields(PartType.Accessory, null, Times: "3", Movements: [new LineFields(Row, "5", [new QuantityFields("kg", "70")])]);
        var plan = Session.Create(SessionInput.Validate(now.AddDays(1), null, [lift, support], now, planned: true).Value!, DateTimeOffset.UnixEpoch);
        plan.PlanForLifts([squat]);
        var results = SessionRun.Steps(plan).Select((step, i) => (step, i)).Where(x => x.step.Kind != RunStepKind.Rest)
            .ToDictionary(x => x.i, x => new RunResult(x.step.MovementId == Row ? 6 : x.step.Reps, x.step.LoadKg));
        Assert.True(SessionRun.Finish(plan, results, now, DateTimeOffset.UnixEpoch));

        Assert.Equal([squat], plan.PlannedLifts);
        Assert.Empty(plan.PlannedSkills);
        Assert.Equal((75m, false), LoadProgression.Next([plan], Row, null, barbell: true, Prescription.Strength));
        Assert.Null(LoadProgression.Next([plan], squat, null, barbell: true, Prescription.Strength));
    }

    /// <summary>A plan of 3 sets of a carry at a load, held for these seconds (null: done without a time).</summary>
    private static Session Held(string load, params int?[] seconds)
    {
        var now = new DateTime(2026, 12, 14, 18, 0, 0);
        var part = new PartFields(PartType.Accessory, null, Times: "3", Movements: [new LineFields(Carry.Id, null, [new QuantityFields("kg", load)])]);
        var plan = Session.Create(SessionInput.Validate(now.AddDays(1), null, [part], now, planned: true).Value!, DateTimeOffset.UnixEpoch);
        // The data layer gives a line its movement; the run times a carry by its name.
        foreach (var line in plan.Parts.SelectMany(p => p.Lines()).SelectMany(l => l))
        {
            typeof(PartMovement).GetProperty(nameof(PartMovement.Movement))!.SetValue(line, Carry);
        }

        var results = seconds.Select((s, i) => (s, i)).ToDictionary(x => x.i, x => new RunResult(null, decimal.Parse(load, System.Globalization.CultureInfo.InvariantCulture), x.s));
        Assert.True(SessionRun.Finish(plan, results, now, DateTimeOffset.UnixEpoch));
        return plan;
    }

    /// <summary>A plan of 3 sets of 12, or of <paramref name="planned"/> reps, at a load, done with these reps, the last sets skipped.</summary>
    private static Session Done(Guid movement, string load, int reps, bool pair = false, int skipped = 0, int planned = 12)
    {
        var now = new DateTime(2026, 12, 14, 18, 0, 0);
        var part = new PartFields(PartType.Accessory, null, Times: "3", Movements:
            [new LineFields(movement, planned.ToString(System.Globalization.CultureInfo.InvariantCulture), [new QuantityFields("kg", load, pair)])]);
        var plan = Session.Create(SessionInput.Validate(now.AddDays(1), null, [part], now, planned: true).Value!, DateTimeOffset.UnixEpoch);
        var results = Enumerable.Range(0, 3 - skipped).ToDictionary(i => i, _ => new RunResult(reps, decimal.Parse(load, System.Globalization.CultureInfo.InvariantCulture)));
        Assert.True(SessionRun.Finish(plan, results, now, DateTimeOffset.UnixEpoch));
        return plan;
    }
}
