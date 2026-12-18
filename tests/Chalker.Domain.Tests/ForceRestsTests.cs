namespace Chalker.Domain.Tests;

// #711, ADR 0045 and 0046: the run plays the rests the plan showed between the sets of a Force part.
public class ForceRestsTests
{
    private static readonly MovementCatalogue Catalogue = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static readonly Dictionary<string, Movement> Lifts = Catalogue.All.Where(m => m.IsLift)
        .ToDictionary(m => Movement.KeyOf(m.Name), m => Movement.Seeded(m.Name, true, Now));

    private static Session Plan(string lift, IEnumerable<(int Reps, decimal LoadKg, bool Warmup)> sets, bool search = false, string cap = "20", string times = "1") =>
        SessionRunTests.Plan(new PartFields(PartType.Strength, null, Times: times, CapMinutes: cap, Lifts: [Lifts[lift].Id], FirstPrSearch: search,
            Sets: [.. sets.Select(s => new SetFields($"{s.Reps}", s.LoadKg.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), 0, s.Warmup))]));

    private static IReadOnlyList<int>? Rests(string lift, Session plan, bool proposed = false) =>
        ForceRests.Of(plan.Parts.OfType<StrengthPart>().Single(), Catalogue.Find(lift)!, proposed);

    [Theory]
    [InlineData("back squat", 1, "back squat", 1, PrBasis.Record)]
    [InlineData("deadlift", 3, "deadlift", 3, PrBasis.Record)]
    [InlineData("back squat", 5, "back squat", 5, PrBasis.Record)]
    [InlineData("snatch", 1, "snatch", 1, PrBasis.Record)]
    [InlineData("front squat", 1, "front squat", 5, PrBasis.Estimate)]
    [InlineData("back squat", 5, "back squat", 1, PrBasis.Estimate)]
    [InlineData("clean", 1, "back squat", 1, PrBasis.Estimate)]
    [InlineData("back squat", 3, null, 0, PrBasis.FirstPr)]
    [InlineData("snatch", 1, null, 0, PrBasis.FirstPr)]
    public void A_PR_attempt_rests_as_its_plan_shows(string lift, int reps, string? recorded, int recordedReps, PrBasis basis)
    {
        RepMaxRecord[] records = recorded is null ? []
            : [RepMaxRecord.Create(Lifts[recorded].Id, new RepMaxInput.Valid(recordedReps, 100, new DateOnly(2026, 11, 1), null), Now)];
        var attempt = PrAttempts.For(Lifts[lift], Catalogue.Find(lift)!, reps, [.. Lifts.Values], records, Catalogue, new DateOnly(2026, 12, 10));
        Assert.Equal(basis, attempt.Basis);
        var sets = attempt.PlanSets.ToList();

        var plan = Plan(lift, sets.Select(s => (s.Reps, s.LoadKg, s.Kind == PrSetKind.Warmup)), search: basis == PrBasis.FirstPr && !attempt.Drop);

        Assert.Equal(sets.SkipLast(1).Select(s => s.RestSeconds), Rests(lift, plan));
    }

    [Theory]
    [InlineData("back squat", 180)]
    [InlineData("snatch", 120)]
    public void The_lift_of_a_Renfo_rests_1_30_after_a_warm_up_set_then_as_its_prescription(string lift, int rest)
    {
        var part = RenfoPlanner.LiftPartOf(Catalogue.Find(lift)!, 100, 20);
        var plan = Plan(lift, part.Sets.Select(s => (s.Reps, s.LoadKg, s.IsWarmup)));

        Assert.Equal(part.Sets.SkipLast(1).Select(s => s.IsWarmup ? 90 : rest), Rests(lift, plan, proposed: true));
        // The same sets typed by hand are an ordinary part.
        Assert.Null(Rests(lift, plan));
    }

    [Fact]
    public void An_ordinary_Force_part_has_no_rest()
    {
        Assert.Null(Rests("back squat", Plan("back squat", [(5, 100, false), (5, 100, false), (5, 100, false)])));
        Assert.Null(Rests("back squat", Plan("back squat", [(5, 50, true), (1, 100, false)])));
        Assert.Null(Rests("back squat", Plan("back squat", [(5, 100, false)]), proposed: true));
    }

    // The cap of 20 min holds the 12 min of rest, and the sets share the 8 left; the steps the server counts do not change.
    [Fact]
    public void The_rests_stand_on_the_page_only_within_the_cap_of_the_part()
    {
        var plan = Plan("back squat", [(5, 52.5m, true), (3, 72.5m, true), (1, 90, true), (1, 100, false), (1, 105, false), (1, 107.5m, false)]);

        var paced = SessionRun.Paced(plan, forceRests: part => ForceRests.Of(part, Catalogue.Find("back squat")!, false));

        Assert.Equal([null, 90, null, 90, null, 180, null, 180, null, 180, (int?)null], paced.Select(s => s.Seconds));
        Assert.All(paced.Where(s => s.Kind == RunStepKind.Rest), s => Assert.True(s.BetweenSets));
        Assert.Equal(20 * 60, paced.Sum(s => s.Cost));
        Assert.Equal(6, SessionRun.Steps(plan).Count);
        Assert.Equal(SessionRun.Steps(plan).Select(s => s.Force), paced.Where(s => !s.BetweenSets).Select(s => s.Force));
    }

    [Fact]
    public void A_cap_too_short_for_the_rests_still_plans_the_time_of_each_set()
    {
        var plan = Plan("back squat", [(5, 50, true), (1, 100, false), (1, 105, false)], cap: "5");

        var paced = SessionRun.Paced(plan, forceRests: part => ForceRests.Of(part, Catalogue.Find("back squat")!, false));

        Assert.Equal([45, 180, 45, 180, 45], paced.Select(s => s.Cost));
    }
}
