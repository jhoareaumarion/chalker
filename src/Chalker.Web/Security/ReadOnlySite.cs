using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Security;

/// <summary>
/// A page that is only there to change something: closed, its question and its form included, to an athlete for whom the site
/// no longer takes that change (#1139). Without it a page can be read, and what is sent to it changes the logbook.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
internal sealed class ChangesAttribute(SiteChange change = SiteChange.Logbook) : Attribute
{
    public SiteChange Change => change;

    /// <summary>« À envoyer » opens it to show an entry that the site refused, as it was typed.</summary>
    public bool ShowsKeptEntries { get; init; }
}

/// <summary>What changes nothing of the athlete's, and answers whatever became of their logbook: signing out, the errors, the privacy page...</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
internal sealed class AlwaysOpenAttribute : Attribute;

/// <summary>
/// Whether the site takes a change of an athlete: the one place that decides, for the gate in front of the pages and for the
/// save, which holds the athlete's row when it asks. The day is that of the athlete's own calendar.
/// </summary>
internal sealed class SiteRules(ChalkerSettings settings, TimeProvider time)
{
    public bool Allows(Athlete athlete, SiteChange change) => athlete.MayChange(change, TodayOf(athlete));

    public DateTimeOffset Now => time.GetUtcNow();

    public DateOnly TodayOf(Athlete athlete) => DayOf(athlete, time.GetUtcNow());

    public DateOnly DayOf(Athlete athlete, DateTimeOffset at) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, Clock.ZoneOf(athlete.TimeZone, settings.TimeZone)).DateTime);
}

/// <summary>A change that the save refused: the athlete switched, or the agreed date came, since the gate let the request in.</summary>
internal sealed class SiteIsReadOnlyException() : Exception("The site is read only for this athlete.");

/// <summary>What the home page says of the switch before or without it (#1139).</summary>
internal enum SwitchNotice
{
    None,
    Invitation,
    ReadOnlySoon,
    Undone,
}

/// <summary>What the pages of a request need to know of it. Before the gate has read the athlete, and for nobody, the site is open.</summary>
internal sealed class SiteState(SiteRules rules)
{
    private Athlete? _athlete;

    /// <summary>The logbook cannot be changed here any more.</summary>
    public bool ReadOnly { get; private set; }

    public bool Switched { get; private set; }

    /// <summary>Read only by the date agreed with the operator, without a switch.</summary>
    public bool ByDate => ReadOnly && !Switched;

    /// <summary>There is no logbook on the site: deleted, or never there.</summary>
    public bool Gone { get; private set; }

    /// <summary>The form of the page holds an entry that the site refused, and cannot be sent.</summary>
    public bool ShowsKeptEntry { get; set; }

    public DateOnly? ReadOnlyFrom => _athlete?.ReadOnlyFrom;

    /// <summary>The operator spoke of the app with them: invited, or a date agreed. Nobody else hears of it.</summary>
    public bool Proposed => _athlete is { SwitchedAt: null } and ({ AppInvitedAt: not null } or { ReadOnlyFrom: not null });

    public DateOnly? UndoneOn => Day(_athlete?.SwitchUndoneAt);

    public DateOnly? UndoneSwitchOn => Day(_athlete?.UndoneSwitchedAt);

    /// <summary>What the home page has to say of the switch, one thing at a time.</summary>
    public SwitchNotice Notice(bool onAndroid) =>
        _athlete is null || ReadOnly ? SwitchNotice.None
        : _athlete.TellsUndo ? SwitchNotice.Undone
        : !onAndroid ? SwitchNotice.None
        : _athlete.AnnouncesReadOnly(rules.TodayOf(_athlete)) ? SwitchNotice.ReadOnlySoon
        : _athlete.ShowsInvitation(rules.Now) ? SwitchNotice.Invitation
        : SwitchNotice.None;

    public DateOnly? SwitchedOn => Day(_athlete?.SwitchedAt);

    public DateOnly? DeletedOn => Day(_athlete?.SiteDeletedAt);

    /// <summary>The first day of the deletion; null once it is past, when only a backup is waited for.</summary>
    public DateOnly? DeletionFrom => _athlete is { DeletionFrom: { } day } && rules.TodayOf(_athlete) <= day ? day : null;

    public void Read(Athlete athlete)
    {
        _athlete = athlete;
        ReadOnly = !rules.Allows(athlete, SiteChange.Logbook);
        Switched = athlete.SwitchedAt is not null;
        Gone = athlete.Logbook is LogbookPlace.Deleted or LogbookPlace.Never;
    }

    private DateOnly? Day(DateTimeOffset? at) => at is { } moment ? rules.DayOf(_athlete!, moment) : null;
}

/// <summary>Set on a request that was refused because the site is read only: the page of the refusal reads it.</summary>
internal sealed record SiteRefusal(bool OfSession);

/// <summary>
/// The gate of the site (#1139, ADR 0066 section 5). Every address refuses what is not read, unless it says otherwise, so a new
/// page is closed until somebody decides. The addresses of the app have a pipeline of their own and are not concerned: none
/// changes the logbook of the site, and the save refuses one that would.
/// </summary>
internal static class ReadOnlySite
{
    /// <summary>On the answer that refuses: a script then keeps the form on screen, as it was typed.</summary>
    public const string Header = "Chalker-Read-Only";

    /// <summary>In the address of a form that « À envoyer » opens to show an entry.</summary>
    public const string KeptEntry = "kept";

    /// <summary>What is shown of a site that has no logbook.</summary>
    public const string GonePath = "/in-the-app";

    public static void UseReadOnlySite(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        // The page of an error is part of the same request: what was read the first time holds. Read again, a database that does
        // not answer would take away the page that says so.
        var errorPage = context.Features.Get<IExceptionHandlerFeature>() is not null || context.Features.Get<IStatusCodeReExecuteFeature>() is not null;
        if (errorPage || context.GetEndpoint() is not { } endpoint || context.User.AthleteId() is not { } id
            || await context.RequestServices.GetRequiredService<ChalkerDbContext>().Athletes.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, context.RequestAborted) is not { } athlete)
        {
            await next(context);
            return;
        }

        var site = context.RequestServices.GetRequiredService<SiteState>();
        site.Read(athlete);
        if (!site.ReadOnly || endpoint.Metadata.GetMetadata<AlwaysOpenAttribute>() is not null)
        {
            await Next(context, next, id);
            return;
        }

        var page = endpoint.Metadata.GetMetadata<ChangesAttribute>();
        var allowed = context.RequestServices.GetRequiredService<SiteRules>().Allows(athlete, page?.Change ?? SiteChange.Logbook);
        if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
        {
            if (allowed)
            {
                await Next(context, next, id);
                return;
            }

            Refuse(context, id);
            return;
        }

        site.ShowsKeptEntry = page is not { ShowsKeptEntries: false } && context.Request.Query.ContainsKey(KeptEntry);
        if (site.Gone && !site.ShowsKeptEntry)
        {
            context.Response.Redirect(GonePath);
        }
        else if (page is not null && !allowed && !site.ShowsKeptEntry)
        {
            context.Response.Redirect("/");
        }
        else
        {
            await Next(context, next, id);
        }
    });

    private static async Task Next(HttpContext context, RequestDelegate next, Guid athlete)
    {
        try
        {
            await next(context);
        }
        catch (SiteIsReadOnlyException) when (!context.Response.HasStarted)
        {
            // Switched between the gate and the save. The state read at the gate is out of date: the refusal is not.
            context.Response.Clear();
            var db = context.RequestServices.GetRequiredService<ChalkerDbContext>();
            db.ChangeTracker.Clear();
            context.RequestServices.GetRequiredService<SiteState>().Read(await db.Athletes.AsNoTracking().SingleAsync(a => a.Id == athlete, context.RequestAborted));
            Refuse(context, athlete);
        }
    }

    /// <summary>422 as for any other refusal of a form: the outbox keeps the entry, with what the page says. The page is that of the error statuses.</summary>
    private static void Refuse(HttpContext context, Guid athlete)
    {
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Chalker.ReadOnlySite")
            .LogInformation("A change of athlete {AthleteId} is refused: the site is read only for them", athlete);
        context.Features.Set(new SiteRefusal(context.Request.Path.StartsWithSegments("/sessions")));
        context.Response.Headers[Header] = "1";
        context.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
    }
}
