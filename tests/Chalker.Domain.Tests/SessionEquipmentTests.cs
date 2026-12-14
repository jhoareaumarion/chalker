namespace Chalker.Domain.Tests;

// #295: what to gather before a planned Renfo.
public class SessionEquipmentTests
{
    private static readonly MovementCatalogue Catalogue = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

    [Fact]
    public void Every_item_is_listed_once_warm_up_included_with_the_weights_of_the_weighted_ones()
    {
        var session = Renfo(
            Part(Line("Band pull-apart"), Line("Ring row")) with { Warmup = true },
            Part(
                Line("DB Bench press", Kg("12.5", pair: true)),
                Line("DB Row", Kg("12.5")),
                Line("Devil press", Kg("20")),
                Line("Back squat", Kg("40")),
                Line("Barbell row", Kg("60")),
                Line("KB Goblet squat"),
                Line("DB Box step-up", Kg("12.5"))),
            Part(Line("Pull-up"), Line("Toes-to-bar"), Line("Wall sit"), Line("Ring row")));

        Assert.Equal(
            [
                new Equipment("barbell", LoadKg: 60),
                new Equipment("dumbbell", 2, 12.5m),
                new Equipment("dumbbell", 1, 20),
                new Equipment("kettlebell"),
                new Equipment("box"),
                new Equipment("rings"),
                new Equipment("pull-up-bar"),
                new Equipment("light-band"),
                new Equipment("wall"),
            ],
            SessionEquipment.For(session, Catalogue));
    }

    [Fact]
    public void A_bell_without_a_load_adds_nothing_to_one_with_it()
    {
        var session = Renfo(Part(Line("DB Row"), Line("DB Bench press", Kg("15", pair: true))));

        Assert.Equal([new Equipment("dumbbell", 2, 15)], SessionEquipment.For(session, Catalogue));
    }

    [Fact]
    public void A_session_that_is_not_a_renfo_has_no_list()
    {
        var session = SessionRunTests.Plan(new PartFields(PartType.FreeForm, "Mobilité"));

        Assert.Empty(SessionEquipment.For(session, Catalogue));
    }

    private static readonly Dictionary<Guid, Movement> Movements = [];

    private static QuantityFields Kg(string value, bool pair = false) => new("kg", value, Pair: pair);

    private static (Movement Movement, LineFields Fields) Line(string name, params QuantityFields[] quantities)
    {
        var seed = Catalogue.Find(Movement.KeyOf(name))!;
        var movement = Movement.Seeded(name, seed.IsLift, DateTimeOffset.UnixEpoch);
        return (movement, new LineFields(movement.Id, "10", [.. quantities]));
    }

    private static (PartFields Fields, Movement[] Movements, bool Warmup) Part(params (Movement Movement, LineFields Fields)[] lines) =>
        (new PartFields(PartType.Accessory, null, Movements: [.. lines.Select(l => l.Fields)]), [.. lines.Select(l => l.Movement)], false);

    // The movement of a line is loaded by the database; a test sets it itself.
    private static Session Renfo(params (PartFields Fields, Movement[] Movements, bool Warmup)[] parts)
    {
        var session = SessionRunTests.Plan([.. parts.Select(p => p.Fields with { Warmup = p.Warmup })]);
        var byId = parts.SelectMany(p => p.Movements).ToDictionary(m => m.Id);
        foreach (var line in session.Parts.SelectMany(p => p.Movements))
        {
            typeof(PartMovement).GetProperty(nameof(PartMovement.Movement))!.SetValue(line, byId[line.MovementId]);
        }

        return session;
    }
}
