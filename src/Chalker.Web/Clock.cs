using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web;

/// <summary>
/// "Now" for the signed-in athlete: in the time zone of their profile (#124), else in the configured one
/// (Chalker__TimeZone, ADR 0009). The zone is read once a request.
/// </summary>
internal sealed class Clock(TimeProvider time, ChalkerSettings settings, ChalkerDbContext db, CurrentAthlete athlete)
{
    private TimeZoneInfo? _zone;

    public Task<DateTimeOffset> Now() => ToLocal(time.GetUtcNow());

    public async Task<DateOnly> Today() => DateOnly.FromDateTime((await Now()).DateTime);

    public async Task<DateTimeOffset> ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, await Zone());

    public async Task<TimeZoneInfo> Zone()
    {
        if (_zone is null)
        {
            var id = await db.Athletes.Where(a => a.Id == athlete.Id).Select(a => a.TimeZone).SingleOrDefaultAsync();
            _zone = ZoneOf(id, settings.TimeZone);
        }

        return _zone;
    }

    /// <summary>The zone of a profile; one the system's time zone data no longer has falls back to the configured one.</summary>
    public static TimeZoneInfo ZoneOf(string? id, TimeZoneInfo fallback) =>
        id is not null && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var chosen) ? chosen : fallback;
}
