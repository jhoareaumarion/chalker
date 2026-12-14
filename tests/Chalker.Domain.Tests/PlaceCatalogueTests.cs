namespace Chalker.Domain.Tests;

public sealed class PlaceCatalogueTests
{
    private static readonly PlaceCatalogue Places = PlaceCatalogue.Parse(Seed("places.json"));
    private static readonly MovementCatalogue Movements = MovementCatalogue.Parse(Seed("movements.json"));

    private static TrainingArea Area(string key) => Places.FindArea(key)!;

    private static SeedMovement Movement(string name) => Movements.Find(Chalker.Domain.Movement.KeyOf(name))!;

    // #312
    [Fact]
    public void The_seed_holds_the_three_areas()
    {
        Assert.Equal(["home", "mvp-floor", "mvp-mezzanine"], Places.All.SelectMany(p => p.Areas).Select(a => a.Key));
        Assert.Equal(["Chez moi", "CrossFit MVP"], Places.All.Select(p => p.Name));
        Assert.Equal(["wall"], Area("home").Implements);
        Assert.Equal(MovementCatalogue.ImplementNames, Area("mvp-floor").Implements);
        Assert.Equal(MovementCatalogue.ImplementNames.Where(i => i != "wall-ball-target"), Area("mvp-mezzanine").Implements);
        Assert.Equal((60m, true), (Area("mvp-mezzanine").MaxBarbellKg, Area("mvp-mezzanine").NoDrop));
        Assert.Null(Places.FindArea("garage"));
        Assert.Null(Places.FindArea(null));
    }

    [Fact]
    public void The_floor_allows_every_movement()
    {
        Assert.All(Movements.All, m => Assert.True(Area("mvp-floor").Allows(m, 200m), m.Name));
    }

    [Theory]
    [InlineData("Push-up", true)]
    [InlineData("Run", true)]
    [InlineData("Back squat", false)]
    [InlineData("Ring row", false)]
    [InlineData("Farmer carry", false)]
    [InlineData("Row erg", false)]
    [InlineData("Double under", false)]
    [InlineData("PVC pass-through", false)]
    [InlineData("Wall ball", false)]
    public void An_area_needs_every_implement_of_a_movement(string name, bool allowed) =>
        Assert.Equal(allowed, Area("home").Allows(Movement(name)));

    [Theory]
    [InlineData("Back squat", true)]
    [InlineData("Sots press", true)]
    [InlineData("Ski erg", true)]
    [InlineData("Power clean", false)]
    [InlineData("Snatch", false)]
    [InlineData("Split jerk", false)]
    [InlineData("Wall ball", false)]
    public void The_mezzanine_has_no_dropping_and_no_target(string name, bool allowed) =>
        Assert.Equal(allowed, Area("mvp-mezzanine").Allows(Movement(name)));

    [Theory]
    [InlineData("Back squat", 60, true)]
    [InlineData("Back squat", 62.5, false)]
    [InlineData("Barbell row", 65, false)]
    [InlineData("DB Row", 65, true)]
    public void The_bar_is_not_over_the_maximum_of_the_area(string name, double kg, bool allowed) =>
        Assert.Equal(allowed, Area("mvp-mezzanine").Allows(Movement(name), (decimal)kg));

    [Theory]
    [InlineData("""{ "places": [] }""", "no place")]
    [InlineData("""{ "places": [{ "key": "a", "name": "A", "areas": [] }] }""", "at least one area")]
    [InlineData("""{ "places": [{ "key": "a", "name": "A", "areas": [{ "key": "x", "name": "X", "implements": ["sled"] }] }] }""", "unknown implement 'sled'")]
    [InlineData("""{ "places": [{ "key": "a", "name": "A", "areas": [{ "key": "x", "name": "X" }, { "key": "x", "name": "Y" }] }] }""", "listed twice")]
    [InlineData("""{ "places": [{ "key": "A b", "name": "", "areas": [{ "key": "x", "name": "X", "maxBarbellKg": 0 }] }] }""", "lower-case slug")]
    public void A_file_that_breaks_a_rule_is_refused(string json, string problem)
    {
        var e = Assert.Throws<InvalidCatalogueException>(() => PlaceCatalogue.Parse(json));

        Assert.Contains(problem, e.Message, StringComparison.Ordinal);
    }

    private static string Seed(string file)
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "seed", file)))
        {
            root = Path.GetDirectoryName(root)!;
        }

        return File.ReadAllText(Path.Combine(root, "seed", file));
    }
}
