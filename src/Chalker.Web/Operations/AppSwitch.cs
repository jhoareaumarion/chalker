using System.Security.Cryptography;
using System.Text.Json;
using Chalker.Domain;
using Microsoft.AspNetCore.DataProtection;

namespace Chalker.Web.Operations;

/// <summary>
/// Where the athlete's logbook is, as the app reads it (#1139). The shape is in docs/reference/switch-to-the-app.md.
/// </summary>
internal sealed record SiteAnswer(
    string State, DateTimeOffset? SwitchedAt, Guid? SwitchedWith, DateOnly? DeletionFrom, DateTimeOffset? DeletedAt, UndoneSwitch? Undone, IReadOnlyList<string> ConnectedApps)
{
    public static SiteAnswer Of(Athlete athlete, ChalkerSettings settings, DateTimeOffset now)
    {
        var state = athlete.Logbook switch
        {
            LogbookPlace.Site => "open",
            LogbookPlace.App => "switched",
            LogbookPlace.Deleted => "deleted",
            _ => "none",
        };
        return new(
            state,
            athlete.Logbook == LogbookPlace.Never ? null : athlete.SwitchedAt,
            athlete.SwitchBackupId,
            athlete.Logbook switch
            {
                LogbookPlace.Site => DeletionFromOf(athlete, settings, now),
                LogbookPlace.App => athlete.DeletionFrom,
                _ => null,
            },
            athlete.SiteDeletedAt,
            athlete is { SwitchUndoneAt: { } at, UndoneSwitchedAt: { } switchedAt } ? new UndoneSwitch(at, switchedAt) : null,
            [.. WearableApp.All.Where(a => a.ConnectedAtOf(athlete) is not null).Select(a => a.Key)]);
    }

    /// <summary>What a switch made now gives: a day of the athlete's calendar.</summary>
    public static DateOnly DeletionFromOf(Athlete athlete, ChalkerSettings settings, DateTimeOffset now) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Clock.ZoneOf(athlete.TimeZone, settings.TimeZone)).DateTime).AddDays(Athlete.DaysBeforeDeletion);
}

/// <summary>The last switch that the operator undid.</summary>
internal sealed record UndoneSwitch(DateTimeOffset At, DateTimeOffset SwitchedAt);

/// <summary>What an export was made of: whose logbook, after which of their changes, and when.</summary>
internal sealed record SiteCopy(Guid Athlete, long Revision, DateTimeOffset MadeAt);

/// <summary>
/// The text that names a copy, given with the export and brought back by the switch. It is sealed: the app has nothing to
/// read in it, and the server knows it for its own.
/// </summary>
internal sealed class SiteCopies(IDataProtectionProvider protection)
{
    private readonly IDataProtector _protector = protection.CreateProtector("Chalker.SiteCopy.v1");

    public string Seal(SiteCopy copy) => _protector.Protect(JsonSerializer.Serialize(copy));

    /// <summary>Null for a text that was not sealed here.</summary>
    public SiteCopy? Open(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<SiteCopy>(_protector.Unprotect(text));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
