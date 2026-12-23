using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>What a session and each of its parts need, and the steps done with the bar: <see cref="SessionEquipment"/>.</summary>
internal sealed class SessionEquipments : Subject
{
    private static readonly DateTime At = new(2026, 12, 10, 18, 30, 0);

    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, session) in MadeUp.Sessions())
        {
            yield return Of(name, session);
        }

        yield return Of("Every movement of the seed", MadeUp.Plan(At, [.. MadeUp.Movements.All.Where(m => !m.IsRest).Chunk(PartMovement.MaxPerPart).Take(SessionInput.MaxParts)
            .Select(some => MadeUp.Renfo("1", [.. some.Select(m => MadeUp.Line(m.Name, "10"))]))]));
        yield return Of("Bells of several weights, in ones and in pairs", MadeUp.Plan(At,
            MadeUp.Renfo("1", Bells("DB Row", "22,5", pair: false), Bells("DB Bench press", "22,5", pair: true), Bells("Devil press", "10", pair: true), Bells("DB Row", "12,5", pair: false), Bells("DB Row", "10", pair: false)),
            MadeUp.Renfo("1", Bells("KB Goblet squat", "24", pair: false), MadeUp.Line("KB Goblet squat", "8"), Bells("KB Goblet squat", "16", pair: true))));
        yield return Of("Bells without a weight", MadeUp.Plan(At, MadeUp.Renfo("1", MadeUp.Line("DB Row", "8"), MadeUp.Line("DB Bench press", "8"))));
        yield return Of("The heaviest load of the bar, warm-up included", MadeUp.Plan(At,
            MadeUp.Renfo("1", MadeUp.Line("Back squat", "5", ("kg", "102,5"))) with { Warmup = true }, MadeUp.Force("Deadlift", ("5", "100"), ("5", "60")), MadeUp.Renfo("1", MadeUp.Line("Barbell row", "5", ("kg", "60")), MadeUp.Line("Barbell row", "5"))));
        yield return Of("A bar without a load", MadeUp.Plan(At, MadeUp.Renfo("1", MadeUp.Line("Back squat", "5"))));
        yield return Of("A warm-up and a Force part are no Renfo", MadeUp.Plan(At, MadeUp.Renfo("1", MadeUp.Line("Ring row", "5")) with { Warmup = true }, MadeUp.Force("Deadlift", ("5", "100"))));
        yield return Of("Words only", MadeUp.Plan(At, MadeUp.FreeForm("Mobilité"), MadeUp.Rest("2:00")));
        yield return Of("A box, by its height", MadeUp.Plan(At, MadeUp.Amrap("12", null, null, MadeUp.Line("Box jump", "10", ("cm", "60")), MadeUp.Line("DB Box step-up", "10", ("kg", "15")))));

        // A set of 0 kg cannot be typed today.
        var unloaded = MadeUp.Plan(At, MadeUp.Force("Deadlift", ("5", "100")), MadeUp.Renfo("1", MadeUp.Line("Ring row", "5")));
        SessionTextData.Set(unloaded.Parts.OfType<StrengthPart>().Single().Sets[0], nameof(StrengthSet.LoadKg), 0m);
        yield return Of("A set of 0 kg", unloaded);

        // An athlete's movements under names of the seed, which the seed has not completed: one of them a lift.
        var row = Movement.AddedBy(MadeUp.Id("The athlete who added a movement"), "DB Row", isLift: false, MadeUp.Created);
        var squat = Movement.AddedBy(MadeUp.Id("The athlete who added a movement"), "Overhead squat", isLift: true, MadeUp.Created);
        var own = MadeUp.Plan(At, MadeUp.Renfo("1", Bells("DB Row", "20", pair: true), MadeUp.Line("Overhead squat", "5", ("kg", "40"))));
        foreach (var line in own.Parts[0].Movements)
        {
            var movement = line.Movement!.Name == row.Name ? row : squat;
            SessionTextData.Set(line, nameof(PartMovement.MovementId), movement.Id);
            SessionTextData.Set(line, nameof(PartMovement.Movement), movement);
        }

        yield return Of("An athlete's own movements under names of the seed", own, row, squat);
    }

    private static Case Of(string name, Session session, params Movement[] own) => new(name,
        new { session, own, steps = SessionRun.Steps(session).Select(s => new { s.Line, s.Force }), implementNames = MovementCatalogue.ImplementNames },
        () => new
        {
            all = SessionEquipment.For(session, MadeUp.Movements),
            parts = session.Parts.Select(p => SessionEquipment.Of(p, MadeUp.Movements)),
            bar = SessionRun.Steps(session).Select(s => SessionEquipment.UsesBar(s, MadeUp.Movements)),
        });

    private static LineFields Bells(string movement, string kg, bool pair) => new(MadeUp.Movement(movement).Id, "8", [new("kg", kg, Pair: pair)]);
}
