using Chalker.Domain;

namespace Chalker.Domain.Tests;

// #429, ADR 0040.
public class MovementCompletionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_seeded_movement_is_seeded_and_completing_it_changes_nothing()
    {
        var movement = Movement.Seeded("Back squat", isLift: true, Now);

        movement.Complete(Now.AddDays(1));

        Assert.True(movement.IsSeeded);
        Assert.Null(movement.CompletedAt);
    }

    [Fact]
    public void A_movement_an_athlete_added_is_seeded_once_completed_and_keeps_its_author()
    {
        var author = Guid.CreateVersion7();
        var movement = Movement.AddedBy(author, "Sandbag carry", isLift: false, Now);
        Assert.False(movement.IsSeeded);

        movement.Complete(Now.AddDays(1));
        movement.Complete(Now.AddDays(2));

        Assert.True(movement.IsSeeded);
        Assert.Equal(Now.AddDays(1), movement.CompletedAt);
        Assert.Equal(author, movement.CreatedByAthleteId);
    }
}
