namespace Chalker.Domain.Tests;

// #265, ADR 0032: a planned session as the steps to do.
public class SessionRunTests
{
    private static readonly Guid Row = Guid.NewGuid();
    private static readonly Guid Hold = Guid.NewGuid();
    private static readonly Guid Rest = Guid.NewGuid();

    internal static Session Plan(params PartFields[] parts)
    {
        var now = new DateTime(2026, 12, 5, 18, 30, 0);
        var (input, errors) = SessionInput.Validate(now, null, parts, now, planned: true);
        Assert.Empty(errors);
        return Session.Create(input!, new DateTimeOffset(now, TimeSpan.Zero));
    }

    internal static PartFields Superset(string times = "3") => new(PartType.Accessory, null, Times: times, Movements:
    [
        new LineFields(Row, "12", [new QuantityFields("kg", "20")]),
        new LineFields(Hold, null, [new QuantityFields("s", "30")]),
        new LineFields(Rest, "1:30", IsRest: true),
    ]);

    [Fact]
    public void A_part_done_several_times_repeats_its_round_without_a_closing_rest()
    {
        var steps = SessionRun.Steps(Plan(Superset()));

        Assert.Equal(
            [RunStepKind.Set, RunStepKind.Timed, RunStepKind.Rest, RunStepKind.Set, RunStepKind.Timed, RunStepKind.Rest, RunStepKind.Set, RunStepKind.Timed],
            steps.Select(s => s.Kind));
        Assert.Equal([1, 1, 1, 2, 2, 2, 3, 3], steps.Select(s => s.Round));
        Assert.Equal((12, 20m, true), (steps[0].Reps, steps[0].LoadKg, steps[0].Loadable));
        Assert.Equal(30, steps[1].Seconds);
    }

    // 45 s a set, its time for an effort, the rests, and a minute to set up a working part.
    [Fact]
    public void Each_step_has_its_planned_time()
    {
        var steps = SessionRun.Steps(Plan(Superset("2")));

        Assert.Equal([105, 30, 90, 45, 30], steps.Select(s => s.Cost));
    }

    [Fact]
    public void A_force_part_shares_its_cap_between_its_sets_and_a_text_part_is_one_step()
    {
        var steps = SessionRun.Steps(Plan(
            new PartFields(PartType.Strength, null, Lifts: [Row], Sets: [new SetFields("5", "80"), new SetFields("5", "80")], CapMinutes: "10"),
            new PartFields(PartType.FreeForm, "Mobilité")));

        Assert.Equal([RunStepKind.Set, RunStepKind.Set, RunStepKind.Free], steps.Select(s => s.Kind));
        Assert.Equal([300, 300, 0], steps.Select(s => s.Cost));
    }
}
