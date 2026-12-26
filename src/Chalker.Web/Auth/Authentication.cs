using System.Security.Claims;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Chalker.Web.Auth;

/// <summary>OIDC sign-in against Keycloak with a server-side session (ADR 0004).</summary>
internal static class Authentication
{
    public const string CookieName = "__Host-chalker";
    public const string SigninUnavailablePath = "/error/signin-unavailable";
    public const string AccessDeniedPath = "/error/access-denied";

    /// <summary>The fallback for every endpoint: a signed-in member of the Chalker group.</summary>
    public static AuthorizationPolicy AthletePolicy { get; } =
        new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireClaim(ChalkerClaims.AthleteId).Build();

    /// <summary>Any signed-in user, member or not: for sign-out.</summary>
    public const string SignedInPolicy = "SignedIn";

    public static void AddChalkerAuthentication(this IServiceCollection services, ChalkerSettings settings)
    {
        services.AddSingleton<DbTicketStore>();
        services.AddSingleton<Microsoft.Extensions.Options.IConfigureOptions<CookieAuthenticationOptions>, UseDbTicketStore>();

        services
            .AddAuthentication(o =>
            {
                o.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                o.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
            })
            .AddCookie(o =>
            {
                o.Cookie.Name = CookieName;
                o.Cookie.Path = "/";
                o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.ExpireTimeSpan = settings.Auth.SessionLifetime;
                o.SlidingExpiration = false;
                o.Events.OnRedirectToAccessDenied = c =>
                {
                    c.Response.Redirect(c.HttpContext.User.HasClaim(claim => claim.Type == ChalkerClaims.Newcomer) ? NewcomerPath : AccessDeniedPath);
                    return Task.CompletedTask;
                };
            })
            .AddOpenIdConnect(o =>
            {
                o.Authority = settings.Auth.Authority.ToString();
                o.ClientId = settings.Auth.ClientId;
                o.ClientSecret = settings.Auth.ClientSecret;
                o.ResponseType = OpenIdConnectResponseType.Code;
                o.ResponseMode = OpenIdConnectResponseMode.Query;
                o.UsePkce = true;
                o.PushedAuthorizationBehavior = PushedAuthorizationBehavior.Disable;
                o.Scope.Clear();
                o.Scope.Add("openid");
                o.Scope.Add("profile");
                o.Scope.Add("email");
                o.MapInboundClaims = false;
                o.GetClaimsFromUserInfoEndpoint = false;
                o.SaveTokens = false;
                o.UseTokenLifetime = false;
                o.DisableTelemetry = true;
                o.CallbackPath = "/signin-oidc";
                o.SignedOutCallbackPath = "/signout-callback-oidc";
                o.SignedOutRedirectUri = "/";
                o.TokenValidationParameters.NameClaimType = ChalkerClaims.Name;
                o.Events.OnRedirectToIdentityProvider = OnRedirectToIdentityProvider;
                o.Events.OnTokenValidated = OnTokenValidated;
                o.Events.OnRemoteFailure = OnRemoteFailure;
            });
    }

    /// <summary>A request made by a script (htmx, the outbox) cannot follow a redirect to Keycloak: it gets 401.</summary>
    private static Task OnRedirectToIdentityProvider(RedirectContext context)
    {
        if (context.Request.Headers.ContainsKey("HX-Request") || context.Request.Headers.ContainsKey(AppliedOnce.Header))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.HandleResponse();
        }

        return Task.CompletedTask;
    }

    /// <summary>Where the sign-in that creates the athlete leads: the welcome page of the starting level.</summary>
    internal const string FirstArrivalPath = "/start";

    /// <summary>Where a member who has no athlete yet leads on Android, instead: the app first, or the site (#1139).</summary>
    internal const string NewcomerPath = "/start/app";

    /// <summary>In the properties of a sign-in: they chose the site, so it creates the athlete.</summary>
    internal const string OnTheSite = "chalker.on-the-site";

    /// <summary>
    /// Replaces the token's principal with the few claims Chalker keeps, and keeps only the ID token
    /// (needed as id_token_hint at sign-out). Access and refresh tokens are discarded.
    /// </summary>
    private static async Task OnTokenValidated(TokenValidatedContext context)
    {
        var token = context.Principal!;
        var subject = token.FindFirst(ChalkerClaims.Subject)?.Value ?? "";
        var issuer = token.FindFirst(ChalkerClaims.Issuer)?.Value ?? "";
        var displayName = Athlete.ChooseDisplayName(
            token.FindFirst(ChalkerClaims.Name)?.Value,
            token.FindFirst(ChalkerClaims.PreferredUsername)?.Value,
            subject);

        var claims = new List<Claim>
        {
            new(ChalkerClaims.Subject, subject),
            new(ChalkerClaims.Issuer, issuer),
            new(ChalkerClaims.Name, displayName),
        };

        // The email claim is always there, empty without an address: a session that lacks it is older than #180.
        claims.Add(new(ChalkerClaims.GivenName, token.FindFirst(ChalkerClaims.GivenName)?.Value ?? ""));
        claims.Add(new(ChalkerClaims.FamilyName, token.FindFirst(ChalkerClaims.FamilyName)?.Value ?? ""));
        claims.Add(new(ChalkerClaims.Email, token.FindFirst(ChalkerClaims.Email)?.Value ?? ""));

        // Group gate (#19): only a member becomes an athlete. A non-member still gets a session, so that
        // the 403 page can offer a working sign-out, but no athlete row is created for them.
        var services = context.HttpContext.RequestServices;
        var auth = services.GetRequiredService<ChalkerSettings>().Auth;
        var member = IsMember(token, auth);
        if (member && services.GetRequiredService<AndroidApp>().Url is not null && !context.Properties!.Items.ContainsKey(OnTheSite)
            && !await AthleteProvisioning.Exists(services.GetRequiredService<ChalkerDbContext>(), issuer, subject))
        {
            claims.Add(new(ChalkerClaims.Newcomer, "yes"));
            context.Properties.RedirectUri = NewcomerPath;
        }
        else if (member)
        {
            var (athlete, created) = await AthleteProvisioning.SignIn(
                services.GetRequiredService<ChalkerDbContext>(), issuer, subject, displayName, services.GetRequiredService<TimeProvider>().GetUtcNow());
            if (created)
            {
                // The first arrival (#448, ADR 0044): step 1 instead of the page asked for. Nothing is stored; later sign-ins keep the usual return URL.
                context.Properties!.RedirectUri = FirstArrivalPath;
            }

            claims.Add(new Claim(ChalkerClaims.AthleteId, athlete.Id.ToString()));
            Log(context.HttpContext).LogInformation("Athlete {AthleteId} signed in", athlete.Id);
        }
        else
        {
            Log(context.HttpContext).LogWarning("Sign-in refused: not a member of the required group");
        }

        context.Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "oidc", ChalkerClaims.Name, "role"));
        // Without this the browser drops the cookie when it closes, which a phone does on its own:
        // the athlete would sign in again long before the session expires.
        context.Properties!.IsPersistent = true;
        context.Properties.StoreTokens([new AuthenticationToken { Name = "id_token", Value = context.TokenEndpointResponse!.IdToken }]);
    }

    /// <summary>The condition of access (ADR 0051): the claim holds the configured value, compared exactly.</summary>
    public static bool IsMember(ClaimsPrincipal token, AuthSettings auth) =>
        token.FindAll(auth.GroupClaim).Any(c => string.Equals(c.Value, auth.RequiredGroup, StringComparison.Ordinal));

    /// <summary>A failed callback (bad state, invalid token, Keycloak down) shows an error page; no session is created.</summary>
    private static Task OnRemoteFailure(RemoteFailureContext context)
    {
        var unreachable = IsIdentityProviderUnreachable(context.Failure);
        Log(context.HttpContext).LogWarning("Sign-in failed: {Reason}", unreachable ? "identity provider unreachable" : context.Failure?.GetType().Name);
        context.Response.Redirect(unreachable ? SigninUnavailablePath : "/error/400");
        context.HandleResponse();
        return Task.CompletedTask;
    }

    /// <summary>True when the exception comes from failing to reach the identity provider over HTTP.</summary>
    public static bool IsIdentityProviderUnreachable(Exception? exception)
    {
        for (var e = exception; e is not null; e = e.InnerException)
        {
            if (e is HttpRequestException or TaskCanceledException or IOException)
            {
                return true;
            }
        }

        return false;
    }

    private static ILogger Log(HttpContext context) =>
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Chalker.Auth");
}
