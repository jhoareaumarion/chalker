using System.Security.Claims;
using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Operations;

/// <summary>
/// The addresses the Android app calls (#1149, ADR 0066). They have a pipeline of their own, so that nothing of the site
/// applies to them: no cookie, no redirect to Keycloak, no HTML error page, and no antiforgery token, which protects a
/// cookie that a browser sends by itself. Without <c>Chalker__Api__Audience</c> they all answer 404. An athlete who switched
/// goes on calling them all: the gate of the site (<see cref="ReadOnlySite"/>) is not in this pipeline. None changes the
/// logbook of the site, and the save refuses one that would (#1139).
/// </summary>
internal static class AppApi
{
    /// <summary>
    /// The oldest version of the app this server answers. An older one tells the athlete to update. Raise it in the change
    /// that stops answering a version already installed on a phone.
    /// </summary>
    public const string OldestAppVersion = "0.0.0";

    public static void UseAppApi(this WebApplication app, ChalkerSettings settings) =>
        app.MapWhen(c => c.Request.Path.StartsWithSegments("/api"), api =>
        {
            api.Use((context, next) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return next(context);
            });
            api.UseExceptionHandler(e => e.Run(AnswerFailure));
            api.UseStatusCodePages(c => WriteError(c.HttpContext));
            if (settings.Api is null)
            {
                api.Run(c =>
                {
                    c.Response.StatusCode = StatusCodes.Status404NotFound;
                    return Task.CompletedTask;
                });
                return;
            }

            api.UseRouting();
            api.UseAuthorization();
            api.UseEndpoints(e =>
            {
                var routes = e.MapGroup("/api").RequireAuthorization(AppTokens.Policy);
                routes.MapGet("/v1/me", Me);
                routes.MapExport();
                if (settings.Backups is not null)
                {
                    routes.MapBackups();
                    routes.MapSwitch();
                }

                routes.MapRelay();
                if (settings.BugReport is not null)
                {
                    // Outside the group: a member without a logbook can report too.
                    e.MapReports(settings);
                    e.MapMovements(settings);
                }

                e.MapNewAthlete(settings);
                e.MapRelayReturn();

                // Any other address or method: the token first, then 404. Without it they would meet the policy of the site.
                routes.Map("/{**path}", () => Results.StatusCode(StatusCodes.Status404NotFound));
            });
        });

    private static async Task<IResult> Me(ClaimsPrincipal user, ChalkerDbContext db, SiteRules rules, CancellationToken cancellation)
    {
        var id = user.AthleteId();
        var athlete = await db.Athletes.AsNoTracking().SingleAsync(a => a.Id == id, cancellation);
        return MeOf(athlete, rules);
    }

    internal static IResult MeOf(Athlete athlete, SiteRules rules) => Results.Ok(new
    {
        athlete = new { id = athlete.Id, displayName = athlete.DisplayName },
        oldestAppVersion = OldestAppVersion,
        site = SiteAnswer.Of(athlete, rules),
    });

    /// <summary>Keycloak, the database or the volume of the backups out of reach is 503: the app tries again later.</summary>
    private static Task AnswerFailure(HttpContext context)
    {
        var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        if (error is UnauthorizedAccessException || Authentication.IsIdentityProviderUnreachable(error))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        }
        else if (error is SiteIsReadOnlyException)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            return context.Response.WriteAsJsonAsync(new { error = "site_read_only" });
        }

        return WriteError(context);
    }

    /// <summary>An error is a status and a code for the app, which has its own texts.</summary>
    private static Task WriteError(HttpContext context)
    {
        var auth = context.RequestServices.GetRequiredService<ChalkerSettings>().Auth;
        var error = context.Response.StatusCode switch
        {
            StatusCodes.Status401Unauthorized => "invalid_token",
            StatusCodes.Status403Forbidden => Authentication.IsMember(context.User, auth) ? "unknown_athlete" : "not_a_member",
            StatusCodes.Status404NotFound => "not_found",
            StatusCodes.Status408RequestTimeout => "timeout",
            StatusCodes.Status409Conflict => "backups_full",
            StatusCodes.Status410Gone => "no_site_logbook",
            StatusCodes.Status413PayloadTooLarge => "too_large",
            StatusCodes.Status422UnprocessableEntity => "damaged",
            StatusCodes.Status429TooManyRequests => "busy",
            StatusCodes.Status503ServiceUnavailable => "unavailable",
            >= 500 => "server_error",
            _ => "bad_request",
        };
        return context.Response.WriteAsJsonAsync(new { error });
    }
}
