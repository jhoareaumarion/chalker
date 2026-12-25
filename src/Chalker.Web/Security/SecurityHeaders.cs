using Chalker.Web.Operations;

namespace Chalker.Web.Security;

/// <summary>Headers sent on every response of the application port (#22, ADR 0002).</summary>
internal static class SecurityHeaders
{
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, ChalkerSettings settings)
    {
        // form-action must allow Keycloak: Chromium applies it to the redirect that follows the sign-out POST.
        // With Open Wearables (ADR 0058), the POST of « Continuer vers Withings », Polar or Garmin is
        // redirected to the consent page of the app.
        var keycloak = settings.Auth.Authority.GetLeftPart(UriPartial.Authority);
        var apps = settings.Wearables is null ? "" : string.Concat(settings.Wearables.Apps.SelectMany(a => a.ConsentOrigins).Select(o => " " + o));
        var policy = string.Join("; ",
            "default-src 'self'",
            "script-src 'self'",
            "style-src 'self'",
            "object-src 'none'",
            "base-uri 'self'",
            "frame-ancestors 'none'",
            $"form-action 'self' {keycloak}{apps}");

        return app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.StrictTransportSecurity = "max-age=31536000";
                headers.XContentTypeOptions = "nosniff";
                headers.ContentSecurityPolicy = policy;
                headers.TryAdd("Referrer-Policy", "same-origin");
                headers.XFrameOptions = "DENY";
                return Task.CompletedTask;
            });
            return next(context);
        });
    }
}
