using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// A workout linked to a session, unlinked, dismissed and drawn again: <see cref="Workout"/>. Each result is that of one
/// change to the workout given; null when the C# says that nothing changed.
/// </summary>
internal sealed class WorkoutChanges : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("Linked to nothing", _ => { });
        yield return Of("Dismissed for a session", w => w.Dismiss(MadeUp.Id("Morning")));
        yield return Of("Linked", w => w.Link(MadeUp.Id("Morning")));
        yield return Of("Linked after it was dismissed", w =>
        {
            w.Dismiss(MadeUp.Id("Morning"));
            w.Link(MadeUp.Id("Morning"));
        });
        yield return Of("Unlinked", w =>
        {
            w.Link(MadeUp.Id("Morning"));
            w.Unlink();
        });
    }

    private static Case Of(string name, Action<Workout> before)
    {
        Workout Made()
        {
            var workout = MadeUp.WithId(MadeUpWorkouts.Full(), "Workout");
            before(workout);
            return workout;
        }

        Workout? After(Func<Workout, bool> change)
        {
            var workout = Made();
            return change(workout) ? workout : null;
        }

        Workout Changed(Action<Workout> change)
        {
            var workout = Made();
            change(workout);
            return workout;
        }

        // Another time, no zones and another watch: a value that came late.
        var drawn = MadeUp.WithId(Workout.Receive("polar", "Other", "running", MadeUpWorkouts.Start.AddMinutes(3), 3000, 150, null, 8000), "Drawn");
        drawn.SetDevice("Pacer");
        drawn.SetHeartRate([90], 5);
        drawn.SetHeartRateSource("wrist");
        var evening = MadeUp.Id("Evening");
        return new(name, new { workout = Made(), sessionId = evening, drawn }, () => new
        {
            linked = After(w => w.Link(evening)),
            unlinked = After(w => w.Unlink()),
            dismissed = Changed(w => w.Dismiss(evening)),
            zones = Changed(w => w.TakeZones(drawn)),
            redrawn = Changed(w => w.Redraw(drawn)),
        });
    }
}
