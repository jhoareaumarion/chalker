using Chalker.Web.Operations;

namespace Chalker.Web;

/// <summary>"Now" in the configured time zone (Chalker__TimeZone), the same for every athlete (ADR 0009).</summary>
internal sealed class Clock(TimeProvider time, ChalkerSettings settings)
{
    public DateTimeOffset Now => ToLocal(time.GetUtcNow());

    public DateTimeOffset ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, settings.TimeZone);
}
