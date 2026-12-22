using Chalker.Web.Operations;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The « Montre » card of a run's summary (#903, ADR 0061 section 4, view 3): before the athlete asks, the way to
/// search; once asked, the workout found, ticked, or « Pas encore là » with a retry.
/// </summary>
internal sealed record RunWatch(ConnectedWatches Watch, bool Asked, WorkoutView? Found);
