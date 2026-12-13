namespace Chalker.Domain.Tests;

// #220: the movements that warm up the muscles a Renfo targets.
public class WarmupMovementsTests
{
    private static readonly MovementCatalogue Catalogue = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

    [Fact]
    public void Every_movement_of_the_lists_is_a_seeded_one() =>
        Assert.All(WarmupMovements.General.Concat(WarmupMovements.Targeted), name => Assert.Equal(name, Catalogue.Find(Movement.KeyOf(name))?.Name));

    [Fact]
    public void Every_muscle_asked_for_is_worked()
    {
        var chosen = WarmupMovements.For(MovementCatalogue.Muscles, Catalogue).Select(n => Catalogue.Find(Movement.KeyOf(n))!.Muscles).ToList();

        Assert.All(MovementCatalogue.Muscles, muscle => Assert.Contains(chosen, m => m.Principal.Contains(muscle) || m.Secondary.Contains(muscle)));
    }

    [Fact]
    public void A_general_movement_opens_then_as_few_targeted_ones_as_needed() =>
        Assert.Equal(["Row erg", "Ring row"], WarmupMovements.For(["lats", "biceps"], Catalogue));

    [Fact]
    public void A_muscle_principal_nowhere_counts_where_it_is_secondary() =>
        Assert.Equal(["Run", "Walking lunge"], WarmupMovements.For(["glutes", "hamstrings"], Catalogue));

    [Fact]
    public void Without_muscles_the_warm_up_is_the_general_movement_alone() =>
        Assert.Equal(["Run"], WarmupMovements.For([], Catalogue));
}
