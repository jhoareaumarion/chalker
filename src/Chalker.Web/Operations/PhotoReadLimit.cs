namespace Chalker.Web.Operations;

/// <summary>At most N photo readings per athlete and hour, counted in memory (ADR 0041): a guard against a loop, not a quota.</summary>
internal sealed class PhotoReadLimit(TimeProvider time) : HourlyLimit(time);
