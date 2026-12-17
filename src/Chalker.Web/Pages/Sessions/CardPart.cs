using Chalker.Domain;

namespace Chalker.Web.Pages.Sessions;

/// <summary>A part of an open card (<c>Differences</c>: what it changes against its benchmark version, null for a part that is not an attempt, #616), with the 1RM of its lifts on the session's date and the sets marked « PR » (#545).</summary>
internal sealed record CardPart(SessionPart Part, IReadOnlyDictionary<Guid, LiftMaxView> Maxes, IReadOnlySet<Guid>? PrSets = null, IReadOnlyList<PrescriptionDifference>? Differences = null);
