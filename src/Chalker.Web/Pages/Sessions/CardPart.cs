using Chalker.Domain;

namespace Chalker.Web.Pages.Sessions;

/// <summary>A part of an open card, with the 1RM of its lifts on the session's date.</summary>
internal sealed record CardPart(SessionPart Part, IReadOnlyDictionary<Guid, LiftMaxView> Maxes);
