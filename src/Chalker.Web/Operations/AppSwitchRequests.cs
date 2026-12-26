using System.Security.Claims;
using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chalker.Web.Operations;

/// <summary>
/// What the app asks for the logbook to be on the phone (#1139): the switch of an athlete of the site, and the account of a
/// new member. The contract is in docs/reference/switch-to-the-app.md.
/// </summary>
internal static class AppSwitchRequests
{
    private sealed record Request(string? Copy, Guid Backup);

    public static void MapSwitch(this IEndpointRouteBuilder routes) => routes.MapPost("/v1/switch", Switch);

    public static void MapNewAthlete(this IEndpointRouteBuilder routes, ChalkerSettings settings) =>
        routes.MapPost("/api/v1/athlete", Create).RequireAuthorization(AppTokens.MemberPolicy(settings.Auth));

    private static async Task<IResult> Switch(
        HttpRequest request, ClaimsPrincipal user, ChalkerDbContext db, BackupStore backups, SiteCopies copies, SiteRules rules, ILoggerFactory loggers, CancellationToken cancellation)
    {
        var (asked, problem) = await AppRelay.Read<Request>(request);
        if (asked is null)
        {
            return problem!;
        }

        if (string.IsNullOrEmpty(asked.Copy) || asked.Backup == Guid.Empty)
        {
            return Results.StatusCode(StatusCodes.Status400BadRequest);
        }

        // Their row first, as a save, a reset, an undo and the backups take it: nothing of them moves until the commit.
        var id = user.AthleteId()!.Value;
        var row = db.Athletes.Where(a => a.Id == id);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        if (await row.ExecuteUpdateAsync(set => set.SetProperty(a => a.TimeZone, a => a.TimeZone), cancellation) == 0)
        {
            // Reset since the token was checked.
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var athlete = await row.AsNoTracking().SingleAsync(cancellation);
        if (athlete.Logbook == LogbookPlace.App && athlete.SwitchBackupId == asked.Backup)
        {
            // Asked again: the first answer was lost. The backup itself may be gone since.
            return Site(athlete, rules);
        }

        if (athlete.Logbook != LogbookPlace.Site)
        {
            return Refused("already_switched");
        }

        if (copies.Open(asked.Copy) is not { } copy || copy.Athlete != id || copy.Revision != athlete.SiteRevision)
        {
            return Refused("site_changed");
        }

        // The file of a backup keeps the time to the millisecond.
        if (backups.OfHeld(id, asked.Backup) is not { } backup || backup.ReceivedAt.ToUnixTimeMilliseconds() < copy.MadeAt.ToUnixTimeMilliseconds())
        {
            return Refused("backup_needed");
        }

        var deletion = SiteAnswer.DeletionFromOf(athlete, rules);
        await row.ExecuteUpdateAsync(
            set => set.SetProperty(a => a.SwitchedAt, rules.Now).SetProperty(a => a.SwitchBackupId, asked.Backup).SetProperty(a => a.DeletionFrom, deletion),
            cancellation);
        // As the database keeps it: the same request sent again gets the same answer.
        athlete = await row.AsNoTracking().SingleAsync(cancellation);
        await transaction.CommitAsync(cancellation);
        loggers.CreateLogger("Chalker.Switch").LogInformation("Athlete {AthleteId} switched to the app", id);
        return Site(athlete, rules);
    }

    /// <summary>A member without an athlete gets one whose logbook is in the app. What is sent is not read, beyond its size.</summary>
    private static async Task<IResult> Create(HttpRequest request, ClaimsPrincipal user, ChalkerDbContext db, SiteRules rules, ILoggerFactory loggers, CancellationToken cancellation)
    {
        var body = new byte[AppRelay.MaxBodyBytes + 1];
        if (await request.Body.ReadAtLeastAsync(body, body.Length, throwOnEndOfStream: false, cancellation) > AppRelay.MaxBodyBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var issuer = user.FindFirst(ChalkerClaims.Issuer)!.Value;
        var subject = user.FindFirst(ChalkerClaims.Subject)!.Value;
        if (user.AthleteId() is null)
        {
            var created = Athlete.FirstInTheApp(issuer, subject, user.FindFirst(ChalkerClaims.Name)!.Value, rules.Now);
            db.Athletes.Add(created);
            try
            {
                await db.SaveChangesAsync(cancellation);
                loggers.CreateLogger("Chalker.Switch").LogInformation("Athlete {AthleteId} created by the app", created.Id);
            }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Asked twice at once, or signed in on the site meanwhile: the one that is there holds.
            }
        }

        return await db.Athletes.AsNoTracking().SingleOrDefaultAsync(a => a.Issuer == issuer && a.Subject == subject, cancellation) is { } athlete
            ? AppApi.MeOf(athlete, rules)
            : Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    private static IResult Site(Athlete athlete, SiteRules rules) => Results.Ok(new { site = SiteAnswer.Of(athlete, rules) });

    private static IResult Refused(string error) => Results.Json(new { error }, statusCode: StatusCodes.Status409Conflict);
}
