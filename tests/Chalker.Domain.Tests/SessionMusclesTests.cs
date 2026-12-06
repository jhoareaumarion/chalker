namespace Chalker.Domain.Tests;

// #61, ADR 0014: the muscles a session worked.
public class SessionMusclesTests
{
    private static readonly MovementCatalogue Catalogue = MovementCatalogue.Parse(File.ReadAllText(MovementCatalogueTests.SeedFile()));

    private static MuscleLevels Of(string name) => Catalogue.Find(Movement.KeyOf(name))!.Muscles;

    [Fact]
    public void The_sample_session_gives_four_principal_muscles_and_triceps_in_support()
    {
        var levels = SessionMuscles.Combine([
            [Of("Back squat")],
            [Of("Power clean")],
            [Of("Thruster"), Of("Pull-up")],
            [Of("Pull-up"), Of("Push-up")],
        ])!;

        Assert.Equal(["quads", "glutes", "erectors", "traps"], levels.Principal);
        Assert.Equal(["triceps"], levels.Support);
        Assert.Equal(["hamstrings", "calves", "abs", "lats", "pecs", "delts", "biceps", "forearms"], levels.Secondary);
    }

    [Fact]
    public void A_session_with_a_single_movement_shows_exactly_its_levels_for_every_catalogue_entry()
    {
        Assert.All(Catalogue.All.Where(m => !m.IsRest), movement =>
        {
            var levels = SessionMuscles.Combine([[movement.Muscles]])!;

            Assert.Equal(movement.Muscles.Principal.Order(StringComparer.Ordinal), levels.Principal.Order(StringComparer.Ordinal));
            Assert.Equal(movement.Muscles.Secondary.Order(StringComparer.Ordinal), levels.Secondary.Order(StringComparer.Ordinal));
            Assert.Equal(movement.Muscles.Support.Order(StringComparer.Ordinal), levels.Support.Order(StringComparer.Ordinal));
        });
    }

    [Fact]
    public void A_movement_without_levels_adds_nothing_but_takes_its_share()
    {
        var alone = SessionMuscles.Combine([[Of("Back squat")], [Of("Pull-up")]])!;
        var shared = SessionMuscles.Combine([[Of("Back squat")], [Of("Pull-up"), null]])!;

        Assert.Contains("lats", alone.Principal);
        Assert.Contains("lats", shared.Secondary);
    }

    [Fact]
    public void Without_any_levels_there_is_no_map()
    {
        Assert.Null(SessionMuscles.Combine([]));
        Assert.Null(SessionMuscles.Combine([[], [null, null]]));
    }
}
