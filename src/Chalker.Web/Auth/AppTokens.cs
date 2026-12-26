using System.Security.Claims;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Auth;

/// <summary>
/// Access tokens of Keycloak, for the addresses under <c>/api</c> and nothing else (#1149, ADR 0066). The site's cookie is
/// another scheme: <see cref="Policy"/> does not read it, and no page reads a token.
/// </summary>
internal static class AppTokens
{
    public const string Scheme = "AppToken";

    /// <summary>A valid token of a member of the organization who is already an athlete.</summary>
    public static AuthorizationPolicy Policy { get; } =
        new AuthorizationPolicyBuilder(Scheme).RequireAuthenticatedUser().RequireClaim(ChalkerClaims.AthleteId).Build();

    /// <summary>A valid token of a member of the organization, an athlete of the site or not.</summary>
    public static AuthorizationPolicy MemberPolicy(AuthSettings auth) =>
        new AuthorizationPolicyBuilder(Scheme).RequireAuthenticatedUser().RequireClaim(auth.GroupClaim, auth.RequiredGroup).Build();

    public static void AddAppTokens(this IServiceCollection services, ChalkerSettings settings)
    {
        if (settings.Api is not { } api)
        {
            return;
        }

        services.AddAuthentication().AddJwtBearer(Scheme, o =>
        {
            // Signature, issuer and expiry are checked by default, against the discovery document of the same realm as the site.
            o.Authority = settings.Auth.Authority.ToString();
            o.Audience = api.Audience;
            o.MapInboundClaims = false;
            o.SaveToken = false;
            o.IncludeErrorDetails = false;
            o.Events = new JwtBearerEvents
            {
                OnMessageReceived = OnMessageReceived,
                OnTokenValidated = OnTokenValidated,
                OnAuthenticationFailed = OnAuthenticationFailed,
            };
        });
    }

    /// <summary>
    /// Asks for the discovery document first, kept in memory once read. Otherwise the handler takes Keycloak out of reach for a
    /// wrong issuer and answers 401, on which the app would ask for a new sign-in.
    /// </summary>
    private static async Task OnMessageReceived(MessageReceivedContext context)
    {
        if (context.Request.Headers.Authorization.Count > 0)
        {
            await context.Options.ConfigurationManager!.GetConfigurationAsync(context.HttpContext.RequestAborted);
        }
    }

    /// <summary>
    /// Keeps of the token who it is for, and finds the athlete by issuer and subject. Nothing is written: the site creates
    /// the athlete, at their first sign-in, and an account that was reset must not come back by itself (#554).
    /// </summary>
    private static async Task OnTokenValidated(TokenValidatedContext context)
    {
        var token = context.Principal!;
        var subject = token.FindFirst(ChalkerClaims.Subject)?.Value;
        var issuer = token.FindFirst(ChalkerClaims.Issuer)?.Value;
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(issuer))
        {
            context.Fail("The token names no account.");
            return;
        }

        var services = context.HttpContext.RequestServices;
        var auth = services.GetRequiredService<ChalkerSettings>().Auth;
        var claims = new List<Claim> { new(ChalkerClaims.Subject, subject), new(ChalkerClaims.Issuer, issuer) };
        if (Authentication.IsMember(token, auth))
        {
            claims.Add(new(auth.GroupClaim, auth.RequiredGroup));
            var athlete = await services.GetRequiredService<ChalkerDbContext>().Athletes
                .Where(a => a.Issuer == issuer && a.Subject == subject)
                .Select(a => (Guid?)a.Id)
                .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
            if (athlete is { } id)
            {
                claims.Add(new(ChalkerClaims.AthleteId, id.ToString()));
            }
            else
            {
                // For the athlete that the app may ask for (#1139).
                claims.Add(new(ChalkerClaims.Name, Domain.Athlete.ChooseDisplayName(
                    token.FindFirst(ChalkerClaims.Name)?.Value, token.FindFirst(ChalkerClaims.PreferredUsername)?.Value, subject)));
            }
        }

        context.Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme));
    }

    /// <summary>The kind of failure only: the message of the exception may quote the token.</summary>
    private static Task OnAuthenticationFailed(AuthenticationFailedContext context)
    {
        context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Chalker.Auth")
            .LogWarning("App token refused: {Reason}",
                Authentication.IsIdentityProviderUnreachable(context.Exception) ? "identity provider unreachable" : context.Exception.GetType().Name);
        return Task.CompletedTask;
    }
}
