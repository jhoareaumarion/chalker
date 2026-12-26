using Chalker.Domain;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// « Créer une séance » from a cardio workout, as <c>Workouts.cshtml.cs</c> makes it with the texts of the site: the handler
/// needs a database, so that its few lines are written again here, around <see cref="Session.Create"/> and <see cref="WorkoutView"/>.
/// </summary>
internal sealed class WorkoutSessions : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A run with its distance", "running", 9230);
        yield return Of("A distance that falls on a half", "cycling", 5850);
        yield return Of("A row without a distance", "rowing_machine", null);
        yield return Of("A swim of 0 m", "pool_swimming", 0);
        yield return Of("A sport without a pace", "strength_training", 9230);
        yield return Of("Started after midnight in Paris", "walking", 3000, new(2026, 12, 15, 23, 30, 45, TimeSpan.Zero));
        yield return Of("In New York", "running", 1000, zone: "America/New_York");
    }

    private static Case Of(string name, string sport, int? meters, DateTimeOffset? start = null, string zone = "Europe/Paris")
    {
        var workout = Workout.Receive("polar", "Xk3aP0", sport, start ?? MadeUpWorkouts.Start, 3120, 148, 184, meters);
        return new(name, new { workout, zone }, () =>
        {
            var text = SessionTextData.Texts<Web.Resources.Sessions>();
            var view = WorkoutView.Of(workout, TimeZoneInfo.FindSystemTimeZoneById(zone), text);
            var spoken = view.SpokenTime(text);
            if (!workout.IsCardio)
            {
                return new { session = (Session?)null, spoken };
            }

            // By its key: WorkoutView.SportName lists the names of the resource, which gives none in this command.
            var named = text["Watch.Sport." + workout.Sport].Value;
            var description = view.Distance is { } distance ? text["Watch.Created", named, distance].Value : named;
            var input = new SessionInput.Valid(DateOnly.FromDateTime(view.Start), new TimeOnly(view.Start.Hour, view.Start.Minute), null, [new FreeFormPart(description)]);
            return new { session = (Session?)Session.Create(input, Now), spoken };
        });
    }

    private static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);
}
