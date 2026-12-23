using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>A workout as it is received, with its zones and its samples, and what it says of itself: <see cref="Workout"/>.</summary>
internal sealed class Workouts : Subject
{
    private static readonly Received Run = new("polar", "Xk3aP0", "running", MadeUpWorkouts.Start, 3120, 148, 184, 9230);

    private static readonly Zone[] Five = [new(1, 93, 111, 480), new(2, 111, 130, 600), new(3, 130, 148, 900), new(4, 148, 167, 650), new(5, 167, 185, 492)];

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("The common model alone", Run);
        yield return Of("A sport without a pace", Run with { Sport = "strength_training" }, Five);
        yield return Of("Values that are not plausible", Run with { DurationSeconds = -5, AverageHeartRate = 0, MaximumHeartRate = 400, DistanceMeters = -1 });
        yield return Of("The lowest values kept", Run with { DurationSeconds = 0, AverageHeartRate = 20, MaximumHeartRate = 250, DistanceMeters = 0 });
        yield return Of("Values just outside", Run with { DurationSeconds = 1, AverageHeartRate = 19, MaximumHeartRate = 251, DistanceMeters = 1 });
        yield return Of("No value", Run with { AverageHeartRate = null, MaximumHeartRate = null, DistanceMeters = null });
        yield return Of("A sport of 40 characters", Run with { Sport = new string('a', 40) });
        yield return Of("A sport of 41 characters", Run with { Sport = new string('a', 40) + "b" });

        yield return Of("The zones in any order", Run, [Five[3], Five[0], Five[4], Five[2], Five[1]]);
        yield return Of("The first of two zones of the same number, and the numbers 0 and 6 not read", Run, [new(0, 60, 93, 30), .. Five, Five[1] with { Seconds = 1 }, new(6, 185, 200, 30)]);
        yield return Of("A second zone of the same number that is not valid", Run, [.. Five, Five[1] with { Seconds = null }]);
        yield return Of("Four zones", Run, Five[..4]);
        yield return Of("A zone without its time", Run, [.. Five[..4], Five[4] with { Seconds = null }]);
        yield return Of("A zone with a time below 0", Run, [.. Five[..4], Five[4] with { Seconds = -1 }]);
        yield return Of("A zone with no time spent", Run, [.. Five[..4], Five[4] with { Seconds = 0 }]);
        yield return Of("A zone without its lower limit", Run, [Five[0] with { Lower = null }, .. Five[1..]]);
        yield return Of("A zone with an upper limit that is not plausible", Run, [.. Five[..4], Five[4] with { Upper = 251 }]);

        yield return Of("A sample a second, some not valid", Run, samples: [100, 102, 104, 106, 108, 120, 121, null, 300, 123, 130], rate: 1);
        yield return Of("Means that fall on a half", Run, samples: [100, 101, 101, 102, 102, 103], rate: 3);
        yield return Of("Samples every 10 seconds leave steps empty", Run, samples: [100, 110], rate: 10);
        yield return Of("Samples every 5 seconds", Run, samples: [100, 110], rate: 5);
        yield return Of("Samples every 7 seconds, the last not valid", Run, samples: [100, 110, 120, 0], rate: 7);
        yield return Of("No sample", Run, samples: [], rate: 1);
        yield return Of("No valid sample", Run, samples: [null, 0, 19, 251], rate: 1);
        yield return Of("The limits of a sample", Run, samples: [20, 250], rate: 5);
        yield return Of("No rate", Run, samples: [100], rate: 0);
        yield return Of("A rate below 0", Run, samples: [100], rate: -1);

        foreach (var source in new[] { "chest", "wrist", "elbow", "Chest" })
        {
            yield return Of($"The source \"{source}\"", Run, source: source);
        }

        yield return Of("A chest strap with samples", Run, samples: [100, 110], rate: 5, source: "chest");
        yield return Of("A Garmin with zones", Run with { Provider = "garmin" }, Five);

        foreach (var (name, device) in new[] { ("of 64 characters", new string('V', 64)), ("of 65 characters", new string('V', 64) + "2"), ("that is blank", " \u00a0 "), ("that is empty", ""), ("with spaces around", " Vantage V3 ") })
        {
            yield return Of($"A model {name}", Run, device: device);
        }
    }

    private static Case Of(string name, Received given, Zone[]? zones = null, int?[]? samples = null, int rate = 0, string? source = null, string? device = null) =>
        new(name, new { given, zones, samples, rate, source, device }, () =>
        {
            var workout = Workout.Receive(given.Provider, given.SourceId, given.Sport, given.StartsAt, given.DurationSeconds, given.AverageHeartRate, given.MaximumHeartRate, given.DistanceMeters);
            if (zones is not null)
            {
                workout.SetZones([.. zones.Select(z => (z.Index, z.Lower, z.Upper, z.Seconds))]);
            }

            if (samples is not null)
            {
                workout.SetHeartRate(samples, rate);
            }

            workout.SetHeartRateSource(source);
            workout.SetDevice(device);
            return new
            {
                workout,
                isCardio = workout.IsCardio,
                pace = workout.Pace,
                dose = workout.CardioDose,
                sources = new[] { null, "chest", "wrist", "elbow" }.SelectMany(choice => new[] { workout.SourceFor(choice, false), workout.SourceFor(choice, true) }),
                showsMaximum = Workout.ShowsMaximum(workout.HeartRateSource),
            };
        });

    private sealed record Received(string Provider, string SourceId, string Sport, DateTimeOffset StartsAt, int DurationSeconds, int? AverageHeartRate, int? MaximumHeartRate, int? DistanceMeters);

    private sealed record Zone(int Index, int? Lower, int? Upper, int? Seconds);
}

/// <summary>Workouts for the subjects about them.</summary>
internal static class MadeUpWorkouts
{
    public static readonly DateTimeOffset Start = new(2026, 12, 15, 18, 5, 0, TimeSpan.FromHours(1));

    /// <summary>A strength workout of 52 minutes with its zones, its samples and its watch.</summary>
    public static Workout Full()
    {
        var workout = Workout.Receive("polar", "Xk3aP0", "strength_training", Start, 3120, 148, 184, null);
        workout.SetZones([(1, 93, 111, 480), (2, 111, 130, 600), (3, 130, 148, 900), (4, 148, 167, 650), (5, 167, 185, 492)]);
        workout.SetHeartRate([100, 110, 120], 5);
        workout.SetHeartRateSource("chest");
        workout.SetDevice("Vantage V3");
        return workout;
    }
}
